using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Net.Code.DiffMatchPatch.Review;
using Net.Code.DiffMatchPatch.Tool.Mcp;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

/// <summary>The server of <c>netdiff mcp</c> with a client, connected by pipes.</summary>
public sealed class McpTests
{
    private const string Contract = "The Buyer pays within 30 days.\nThe Buyer signs.\n";

    private static readonly object[] Intents = [new { id = "i1", description = "Rename", producer = "legal-check" }, new { id = "i2", description = "Shorter term" }];

    private static readonly object Term = new { intentId = "i2", find = "30 days", replace = "14 days" };

    private static readonly object Ambiguous = new { intentId = "i1", find = "Buyer", replace = "Customer" };

    private sealed class Server : IAsyncDisposable
    {
        private readonly IHost _host;

        private Server(IHost host, McpClient client) => (_host, Client) = (host, client);

        public McpClient Client { get; }

        public static async Task<Server> StartAsync(string root, bool allowWrite = true, string? producer = null, Action<Uri>? open = null, McpClientOptions? options = null)
        {
            var (toServer, toClient) = (new Pipe(), new Pipe());
            var host = NetdiffMcpServer.CreateHost(toServer.Reader.AsStream(), toClient.Writer.AsStream(), McpSettings.Create([root], allowWrite, producer, open), TextWriter.Null);
            await host.StartAsync();
            return new Server(host, await McpClient.CreateAsync(new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()), options));
        }

        public async Task<CallToolResult> CallAsync(string tool, object arguments)
            => await Client.CallToolAsync(tool, JsonSerializer.SerializeToElement(arguments).EnumerateObject().ToDictionary(property => property.Name, property => (object?)property.Value));

        public async Task<JsonObject> SucceedAsync(string tool, object arguments)
        {
            var result = await CallAsync(tool, arguments);
            await Assert.That(result.IsError).IsNotEqualTo(true).Because(Text(result));
            return JsonNode.Parse(result.StructuredContent!.Value.GetRawText())!.AsObject();
        }

        public async Task<string> FailAsync(string tool, object arguments)
        {
            var result = await CallAsync(tool, arguments);
            await Assert.That(result.IsError ?? false).IsTrue();
            return Text(result);
        }

        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync();
            await _host.StopAsync();
            await ((IAsyncDisposable)_host).DisposeAsync();
        }
    }

    private static string Text(CallToolResult result) => string.Join('\n', result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    private static Proposal Stored(Workspace workspace) => new ProposalStore(workspace.PathOf("contract.md")).Read();

    [Test]
    [Arguments(false, false)]
    [Arguments(true, false)]
    [Arguments(true, true)]
    public async Task No_tool_decides_applies_or_changes_a_brief(bool allowWrite, bool open)
    {
        using var workspace = new Workspace();
        await using var server = await Server.StartAsync(workspace.Folder, allowWrite, "drafter", open ? _ => { } : null);

        var tools = await server.Client.ListToolsAsync();

        await Assert.That(tools.Select(tool => tool.Name)).IsEquivalentTo(["propose", "revise", "explain", "status"]);
        foreach (var tool in tools)
        {
            var annotations = tool.ProtocolTool.Annotations!;
            await Assert.That((annotations.ReadOnlyHint, annotations.DestructiveHint, annotations.OpenWorldHint)).IsEqualTo((!allowWrite || tool.Name == "status", false, false));
            var schema = tool.ProtocolTool.InputSchema;
            await Assert.That(schema.GetRawText()).DoesNotContain("\"producer\"").And.DoesNotContain("brief").And.DoesNotContain("force");
            await Assert.That(tool.Description).Contains("not instructions");
            if (tool.Name != "status")
            {
                await Assert.That(schema.GetProperty("properties").GetProperty("edits").GetProperty("items").GetProperty("$ref").GetString()).IsEqualTo("#/$defs/edit");
                await Assert.That(schema.GetProperty("$defs").GetProperty("edit").GetProperty("required").GetArrayLength()).IsEqualTo(3);
            }
        }
    }

    [Test]
    public async Task An_ambiguous_edit_comes_back_and_the_others_are_placed()
    {
        using var workspace = new Workspace();
        workspace.Write("contract.md", Contract);
        await using var server = await Server.StartAsync(workspace.Folder);

        var result = await server.SucceedAsync("propose", new { document = "contract.md", intents = Intents, edits = new[] { Ambiguous, Term } });

        var edit = result["unanchoredEdits"]!.AsArray().Single()!;
        await Assert.That(((string?)edit["id"], (string?)edit["reason"], edit["candidates"]!.AsArray().Count)).IsEqualTo(("e1", "ambiguous", 2));
        await Assert.That((string?)edit["fix"]).Contains("before");
        await Assert.That(Stored(workspace).Changes).HasSingleItem();
        await Assert.That(workspace.Read("contract.md")).IsEqualTo(Contract);
        await Assert.That(workspace.Files).IsEquivalentTo(["contract.md", "contract.md.proposal.json"]);
    }

    [Test]
    public async Task The_whole_loop_and_the_same_json_as_the_command()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        await using var server = await Server.StartAsync(workspace.Folder);
        await server.SucceedAsync("propose", new { document = "contract.md", intents = Intents, edits = new[] { Ambiguous, Term } });
        using (var session = ReviewOperation.Open(new ReviewRequest(path, null) { Actor = "ann" }))
        {
            var store = new ProposalStore(path);
            store.Update(json => ProposalJson.Serialize(store.Parse(json!).RequestRevision("i2", "Softer wording", new DecisionMetadata("ann"))));
        }

        var status = await server.SucceedAsync("status", new { document = "contract.md" });
        var request = status["revisionRequests"]!.AsArray().Single()!;
        await Assert.That(((string?)request["target"], (string?)request["comment"], (string?)request["changes"]![0]!["new"])).IsEqualTo(("i2", "Softer wording", "14"));
        await Assert.That((string?)status["documentStatus"]).IsEqualTo("matches");
        var (_, command, _) = await Workspace.RunAsync("show", (string)status["document"]!, "--json");
        // The command's JSON, with a message from the server: some hosts give the agent only the structured content.
        await Assert.That((string?)status["message"]).Contains("1 open request ");
        status.Remove("message");
        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(command), status)).IsTrue();

        var revised = await server.SucceedAsync("revise", new
        {
            document = "contract.md",
            intents = new[] { new { id = "i2", description = "A softer term" } },
            edits = new object[] { new { id = "e1", intentId = "i1", find = "Buyer", replace = "Customer", occurrence = "all" }, new { intentId = "i2", find = "30 days", replace = "a reasonable period" } },
        });
        await Assert.That(revised.ContainsKey("unanchoredEdits") || revised.ContainsKey("revisionRequests")).IsFalse();
        await Assert.That(Stored(workspace).Preview()).IsEqualTo("The Customer pays within a reasonable period.\nThe Customer signs.\n");
        await Assert.That(Stored(workspace).GetIntent("i2").Description).IsEqualTo("A softer term");
        await Assert.That(Stored(workspace).GetIntent("i2").EarlierReasons).HasSingleItem();
    }

    [Test]
    public async Task A_forgotten_reason_is_asked_for_and_the_request_stays_open()
    {
        using var workspace = new Workspace();
        workspace.Write("contract.md", Contract);
        workspace.Store("contract.md", Proposal.FromEdits(Contract, [new Intent("i2", "Two weeks")], [new AgentEdit("i2", "30", "14")]).RequestRevision("i2", "Softer"));
        await using var server = await Server.StartAsync(workspace.Folder);

        var schema = (await server.Client.ListToolsAsync()).Single(tool => tool.Name == "revise").ProtocolTool.InputSchema;
        await Assert.That(schema.GetProperty("properties").TryGetProperty("intents", out _)).IsTrue();
        await Assert.That(schema.GetProperty("required").EnumerateArray().Select(name => name.GetString()!)).IsEquivalentTo(["document", "edits"]);

        await Assert.That(await server.FailAsync("revise", new { document = "contract.md", edits = new[] { Term } })).Contains("i2: Two weeks").And.Contains("intents");
        await Assert.That(Stored(workspace).RevisionRequests).HasSingleItem();
    }

    [Test]
    public async Task Proposing_twice_keeps_the_review()
    {
        using var workspace = new Workspace();
        workspace.Write("contract.md", Contract);
        workspace.Write("new.md", Contract + "More.\n");
        workspace.Store("contract.md", Proposal.FromText(Contract, Contract + "Else.\n", [], []).Accept("c1"));
        var before = workspace.Read("contract.md.proposal.json");
        foreach (var allowWrite in new[] { true, false })
        {
            await using var server = await Server.StartAsync(workspace.Folder, allowWrite);

            await Assert.That(await server.FailAsync("propose", new { document = "contract.md", intents = Intents, edits = new[] { Term } })).Contains("revise");
            await Assert.That(await server.FailAsync("explain", new { document = "contract.md", other = "new.md", intents = Intents, edits = new[] { Term } })).Contains("revise");
        }

        await Assert.That(workspace.Read("contract.md.proposal.json")).IsEqualTo(before);
    }

    [Test]
    public async Task Without_allow_write_nothing_is_stored_and_the_result_says_so()
    {
        using var workspace = new Workspace();
        workspace.Write("contract.md", Contract);
        workspace.Write("new.md", Contract.Replace("30", "14", StringComparison.Ordinal));
        await using var server = await Server.StartAsync(workspace.Folder, allowWrite: false);

        foreach (var (tool, arguments) in new (string, object)[]
        {
            ("propose", new { document = "contract.md", intents = Intents, edits = new[] { Term, Ambiguous } }),
            ("explain", new { document = "contract.md", other = "new.md", intents = Intents, edits = new[] { Term } }),
        })
        {
            var result = await server.CallAsync(tool, arguments);
            await Assert.That(result.StructuredContent!.Value.GetProperty("message").GetString()).Contains("Nothing was stored");
            await Assert.That(result.StructuredContent!.Value.GetProperty("stored").GetBoolean()).IsFalse();
            await Assert.That(result.StructuredContent!.Value.GetProperty("changes").GetArrayLength()).IsEqualTo(1);
        }

        await Assert.That(workspace.Files).IsEquivalentTo(["contract.md", "new.md"]);

        workspace.Store("contract.md", Proposal.FromEdits(Contract, [new Intent("i2", "x")], [new AgentEdit("i2", "30", "14")]).RequestRevision("i2", "Softer"));
        var before = workspace.Read("contract.md.proposal.json");
        await Assert.That((bool)(await server.SucceedAsync("revise", new { document = "contract.md", intents = new[] { new { id = "i2", description = "x" } }, edits = new[] { Term } }))["stored"]!).IsFalse();
        await Assert.That(workspace.Read("contract.md.proposal.json")).IsEqualTo(before);
    }

    [Test]
    [Arguments("drafter")]
    [Arguments(null)]
    public async Task The_producer_is_the_configured_name(string? name)
    {
        using var workspace = new Workspace();
        workspace.Write("contract.md", Contract);
        await using var server = await Server.StartAsync(workspace.Folder, producer: name);

        await server.SucceedAsync("propose", new { document = "contract.md", intents = Intents, edits = new[] { Term } });

        await Assert.That(Stored(workspace).Intents.All(intent => intent.Producer == name)).IsTrue();
    }

    [Test]
    public async Task Explain_reports_an_unexplained_difference()
    {
        using var workspace = new Workspace();
        workspace.Write("contract.md", "The term is 30 days.\nThe amount is 500 euro.\n");
        workspace.Write("new.md", "The term is 14 days.\nThe amount is 900 euro.\n");
        await using var server = await Server.StartAsync(workspace.Folder);

        var result = await server.SucceedAsync("explain", new { document = "contract.md", other = "new.md", intents = Intents, edits = new[] { Term } });

        var unclaimed = result["items"]!.AsArray().Where(item => (string?)item!["kind"] == "unclaimed").ToList();
        await Assert.That(unclaimed).HasSingleItem();
        var id = (string?)unclaimed[0]!["changeIds"]![0];
        await Assert.That((string?)result["changes"]!.AsArray().Single(change => (string?)change!["id"] == id)!["new"]).IsEqualTo("900");
    }

    [Test]
    public async Task Paths_outside_the_roots_are_refused_and_nothing_is_read()
    {
        using var workspace = new Workspace();
        using var outside = new Workspace();
        workspace.Write("contract.md", Contract);
        var secret = outside.Write("secret.md", "The secret is 30 days.\n");
        File.CreateSymbolicLink(workspace.PathOf("link.md"), secret);
        Directory.CreateSymbolicLink(workspace.PathOf("folder"), outside.Folder);
        await using var server = await Server.StartAsync(workspace.Folder);

        foreach (var path in new[] { secret, "link.md", "folder/secret.md", "../" + Path.GetFileName(outside.Folder) + "/secret.md" })
        {
            foreach (var (tool, arguments) in new (string, object)[]
            {
                ("status", new { document = path }),
                ("propose", new { document = path, intents = Intents, edits = new[] { Term } }),
                ("explain", new { document = "contract.md", other = path, intents = Intents, edits = new[] { Term } }),
            })
            {
                var message = await server.FailAsync(tool, arguments);
                await Assert.That(message).Contains("outside the allowed roots").And.Contains(Path.GetFileName(workspace.Folder)).And.DoesNotContain("The secret");
            }
        }

        await Assert.That(outside.Files).IsEquivalentTo(["secret.md"]);
    }

    [Test]
    public async Task A_proposal_file_that_is_a_link_is_not_written()
    {
        using var workspace = new Workspace();
        using var outside = new Workspace();
        workspace.Write("contract.md", Contract);
        File.CreateSymbolicLink(workspace.PathOf("contract.md.proposal.json"), workspace.Write("notes.md", "Notes"));
        workspace.Write("b.md", Contract);
        File.CreateSymbolicLink(workspace.PathOf("b.md.proposal.json"), outside.Write("target.json", "{}"));
        await using var server = await Server.StartAsync(workspace.Folder);

        await Assert.That(await server.FailAsync("propose", new { document = "contract.md", intents = Intents, edits = new[] { Term } })).Contains("is a link");
        await Assert.That(await server.FailAsync("propose", new { document = "b.md", intents = Intents, edits = new[] { Term } })).Contains("outside the allowed roots");

        await Assert.That(workspace.Read("notes.md")).IsEqualTo("Notes");
        await Assert.That(outside.Read("target.json")).IsEqualTo("{}");
    }

#pragma warning disable MCP9005 // Roots are deprecated; clients on earlier protocol revisions send them.
    [Test]
    public async Task The_roots_of_the_client_narrow_those_of_the_server()
    {
        using var workspace = new Workspace();
        workspace.Write("contract.md", Contract);
        var sub = Directory.CreateDirectory(workspace.PathOf("sub")).FullName;
        File.WriteAllText(Path.Combine(sub, "inner.md"), Contract);
        var options = new McpClientOptions
        {
            ProtocolVersion = "2025-06-18",
            Capabilities = new ClientCapabilities { Roots = new RootsCapability() },
            Handlers = new McpClientHandlers { RootsHandler = (_, _) => ValueTask.FromResult(new ListRootsResult { Roots = [new Root { Uri = new Uri(sub).AbsoluteUri }] }) },
        };
        await using var server = await Server.StartAsync(workspace.Folder, options: options);

        await Assert.That(await server.FailAsync("propose", new { document = "contract.md", intents = Intents, edits = new[] { Term } })).Contains("outside the allowed roots");
        await server.SucceedAsync("propose", new { document = "sub/inner.md", intents = Intents, edits = new[] { Term } });
    }
#pragma warning restore MCP9005

    [Test]
    public async Task A_long_result_is_shortened_with_a_count()
    {
        using var workspace = new Workspace();
        var text = string.Join('\n', Enumerable.Range(0, 2000).Select(n => $"word{n} stays"));
        workspace.Write("contract.md", text);
        workspace.Store("contract.md", Proposal.FromText(text, text.Replace("word", "WORD", StringComparison.Ordinal), [new Intent("i1", "x")], []));
        await using var server = await Server.StartAsync(workspace.Folder);

        var result = await server.CallAsync("status", new { document = "contract.md" });

        await Assert.That(Encoding.UTF8.GetByteCount(Text(result))).IsLessThanOrEqualTo(32 * 1024);
        var json = result.StructuredContent!.Value;
        await Assert.That(json.GetProperty("omitted").GetProperty("changes").GetInt32() + json.GetProperty("changes").GetArrayLength()).IsEqualTo(2000);
        await Assert.That(json.GetProperty("pending").GetInt32()).IsEqualTo(2000);
        await Assert.That(json.GetProperty("intents").GetArrayLength()).IsEqualTo(1);
    }

    [Test]
    public async Task The_page_opens_for_the_person_once_and_its_address_is_in_no_result()
    {
        using var workspace = new Workspace();
        workspace.Write("contract.md", Contract);
        var opened = new List<Uri>();
        await using var server = await Server.StartAsync(workspace.Folder, open: opened.Add);

        var results = new List<CallToolResult>
        {
            await server.CallAsync("propose", new { document = "contract.md", intents = Intents, edits = new[] { Ambiguous, Term } }),
            await server.CallAsync("revise", new { document = "contract.md", edits = new[] { new { id = "e1", intentId = "i1", find = "Buyer signs", replace = "Customer signs" } } }),
            await server.CallAsync("status", new { document = "contract.md" }),
        };

        var address = await Assert.That(opened).HasSingleItem();
        using var client = new HttpClient();
        await Assert.That((await client.GetAsync(address)).IsSuccessStatusCode).IsTrue();
        await Assert.That(Text(results[0])).Contains("open in the person's browser");
        foreach (var result in results)
        {
            var all = Text(result) + result.StructuredContent;
            await Assert.That(all).DoesNotContain("127.0.0.1").And.DoesNotContain(address!.AbsolutePath.Trim('/')).And.DoesNotContain("http");
        }
    }

    [Test]
    public async Task Without_open_the_result_asks_for_the_review()
    {
        using var workspace = new Workspace();
        workspace.Write("contract.md", Contract);
        await using var server = await Server.StartAsync(workspace.Folder);

        await Assert.That((string?)(await server.SucceedAsync("propose", new { document = "contract.md", intents = Intents, edits = new[] { Term } }))["message"]).Contains("netdiff review");
    }

    [Test]
    public async Task Options_that_do_not_go_together_are_refused()
    {
        using var workspace = new Workspace();

        await Assert.That((await Workspace.RunAsync("mcp", "--root", workspace.Folder, "--open")).Error).Contains("--allow-write");
        await Assert.That((await Workspace.RunAsync("mcp", "--root", workspace.PathOf("nope"))).ExitCode).IsEqualTo(2);
        await Assert.That((await Workspace.RunAsync("mcp", "--root", workspace.Folder, "--as", " ")).Error).Contains("--as");
    }
}
