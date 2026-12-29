using System.CommandLine;
using System.CommandLine.Parsing;
using Net.Code.DiffMatchPatch.Tool.Mcp;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>The <c>netdiff</c> command line: its commands, options and exit codes.</summary>
internal static class NetdiffCommand
{
    /// <summary>Runs the command line: results go to <paramref name="output"/>, one message per failure to <paramref name="error"/>.</summary>
    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error, TextReader input, Action<Uri>? openBrowser = null, CancellationToken cancellationToken = default)
    {
        var root = Create(output, error, input, openBrowser ?? Browser.Open);
        // A document may have a name that starts with "@": no response files.
        var parsed = root.Parse(args, new ParserConfiguration { ResponseFileTokenReplacer = null });
        if (parsed.Errors.Count > 0)
        {
            await error.WriteLineAsync($"{parsed.Errors[0].Message} See 'netdiff --help'.");
            return ExitCodes.Error;
        }

        try
        {
            return await parsed.InvokeAsync(new InvocationConfiguration { Output = output, Error = error, EnableDefaultExceptionHandler = false }, cancellationToken);
        }
        catch (ToolException e)
        {
            await error.WriteLineAsync(e.Message);
            return e.ExitCode;
        }
    }

    private static RootCommand Create(TextWriter output, TextWriter error, TextReader input, Action<Uri> openBrowser) => new("Review the changes proposed to a text file, reason by reason, and write what you accept.")
    {
        Review(output, error, openBrowser),
        Show(output),
        Apply(output),
        Propose(output, input),
        Revise(output, input),
        Explain(output, input),
        Mcp(error, openBrowser),
    };

    private static Command Review(TextWriter output, TextWriter error, Action<Uri> openBrowser)
    {
        var document = Document();
        var other = new Argument<string?>("other")
        {
            Description = "Another version of the document: every difference becomes a change to decide",
            Arity = ArgumentArity.ZeroOrOne,
        };
        var name = new Option<string?>("--as") { Description = "The name stored with each decision; by default your user name", HelpName = "name" };
        var noOpen = new Option<bool>("--no-open") { Description = "Print the address of the page without opening the browser" };
        var force = new Option<bool>("--force") { Description = "With two files, replace a stored proposal and its decisions" };
        var encoding = EncodingOption();
        var format = new Option<string?>("--format") { Description = "How the page shows the document: by default .md and .markdown are Markdown", HelpName = "markdown|text" };
        format.AcceptOnlyFromAmong(ReviewOperation.Markdown, ReviewOperation.PlainText);
        var command = new Command("review", "Open the review of a document in a local page.") { document, other, name, noOpen, force, format, encoding };
        command.SetAction((result, cancellationToken) => ReviewOperation.RunAsync(
            new ReviewRequest(result.GetRequiredValue(document), result.GetValue(other))
            {
                Actor = result.GetValue(name),
                Force = result.GetValue(force),
                Format = result.GetValue(format),
                Encoding = result.GetValue(encoding),
            },
            output,
            error,
            result.GetValue(noOpen) ? null : openBrowser,
            cancellationToken));
        return command;
    }

    private static Command Show(TextWriter output)
    {
        var document = Document();
        var json = new Option<bool>("--json") { Description = "Print one JSON object" };
        var encoding = EncodingOption();
        var command = new Command("show", "Report a review: exit code 0 when it is finished, 1 when something is pending or needs attention.") { document, json, encoding };
        command.SetAction(result =>
        {
            var report = ShowReport.Create(new ProposalStore(result.GetRequiredValue(document)), result.GetValue(encoding));
            if (result.GetValue(json))
            {
                output.WriteLine(report.ToJson());
            }
            else
            {
                output.Write(report.ToText());
            }

            return report.ExitCode;
        });
        return command;
    }

    private static Command Apply(TextWriter output)
    {
        var document = Document();
        var to = new Option<string?>("--output", "-o") { Description = "Write to this file and leave the document as it is", HelpName = "file" };
        var partial = new Option<bool>("--partial") { Description = "Leave out the changes that are still to decide" };
        var encoding = EncodingOption();
        var command = new Command("apply", "Write the document with the accepted changes.") { document, to, partial, encoding };
        command.SetAction(result =>
        {
            output.WriteLine(ApplyOperation.Run(new ProposalStore(result.GetRequiredValue(document)), result.GetValue(encoding), result.GetValue(partial), result.GetValue(to)));
            return ExitCodes.Ok;
        });
        return command;
    }

    private static Command Propose(TextWriter output, TextReader input)
    {
        var document = Document();
        var force = ForceOption();
        var agent = new AgentCommandOptions();
        var command = new Command("propose", "Store an agent's edits as a proposal to review: exit code 1 when an edit was not placed.") { document, force };
        agent.AddTo(command);
        command.SetAction(result =>
        {
            var store = new ProposalStore(result.GetRequiredValue(document));
            return agent.Write(result, output, AgentOperations.Propose(store, agent.ReadEdits(result, input), agent.Options(result) with { Force = result.GetValue(force) }));
        });
        return command;
    }

    private static Command Revise(TextWriter output, TextReader input)
    {
        var document = Document();
        var agent = new AgentCommandOptions();
        var command = new Command("revise", "Correct edits that were not placed and answer the reviewer's requests, with the reason of what changes: exit code 1 when an edit still has no place.") { document };
        agent.AddTo(command);
        command.SetAction(result =>
        {
            var store = new ProposalStore(result.GetRequiredValue(document));
            return agent.Write(result, output, AgentOperations.Revise(store, agent.ReadEdits(result, input), agent.Options(result)));
        });
        return command;
    }

    private static Command Explain(TextWriter output, TextReader input)
    {
        var document = Document();
        var other = new Argument<string>("other") { Description = "The new version of the document" };
        var force = ForceOption();
        var agent = new AgentCommandOptions();
        var command = new Command("explain", "Store the differences between two files with an agent's reasons for them: exit code 1 when a reason matches no difference.") { document, other, force };
        agent.AddTo(command);
        command.SetAction(result =>
        {
            var store = new ProposalStore(result.GetRequiredValue(document));
            return agent.Write(result, output, AgentOperations.Explain(store, result.GetRequiredValue(other), agent.ReadEdits(result, input), agent.Options(result) with { Force = result.GetValue(force) }));
        });
        return command;
    }

    private static Command Mcp(TextWriter error, Action<Uri> openBrowser)
    {
        var roots = new Option<string[]>("--root")
        {
            Description = "A folder the tools may use; repeat it for more. By default the working directory",
            HelpName = "folder",
            Arity = ArgumentArity.ZeroOrMore,
        };
        var allowWrite = new Option<bool>("--allow-write") { Description = "Store proposals beside the documents; without it the tools only check edits. Documents are never written by a tool" };
        var name = new Option<string?>("--as") { Description = "The name of the agent, shown to the reviewer", HelpName = "name" };
        var open = new Option<bool>("--open") { Description = "Open the review in your browser after a proposal; needs --allow-write" };
        var command = new Command("mcp", "Run an MCP server for agents on standard input and output, with the tools propose, revise, explain and status.") { roots, allowWrite, name, open };
        command.SetAction(async (result, cancellationToken) =>
        {
            var settings = McpSettings.Create(result.GetValue(roots) ?? [], result.GetValue(allowWrite), result.GetValue(name), result.GetValue(open) ? openBrowser : null);
            // Standard output is the protocol's: whatever else is written goes to standard error.
            var protocol = Console.OpenStandardOutput();
            Console.SetOut(error);
            await NetdiffMcpServer.RunAsync(Console.OpenStandardInput(), protocol, settings, error, cancellationToken);
            return ExitCodes.Ok;
        });
        return command;
    }

    /// <summary>The options that the commands of an agent have in common.</summary>
    private sealed class AgentCommandOptions
    {
        private readonly Option<string?> _edits = new("--edits") { Description = "The file with the agent's intents and edits as JSON; by default standard input", HelpName = "file" };
        private readonly Option<string?> _name = new("--as") { Description = "The name of the agent, shown to the reviewer", HelpName = "name" };
        private readonly Option<bool> _json = new("--json") { Description = "Print one JSON object" };
        private readonly Option<string?> _encoding = EncodingOption();

        public void AddTo(Command command)
        {
            command.Add(_edits);
            command.Add(_name);
            command.Add(_json);
            command.Add(_encoding);
        }

        public AgentOptions Options(ParseResult result)
            => new() { Producer = AgentInput.CheckName(result.GetValue(_name)), Encoding = result.GetValue(_encoding) };

        public string ReadEdits(ParseResult result, TextReader input)
            => result.GetValue(_edits) is { } file ? TextDocument.Read(file, null).Text : input.ReadToEnd().TrimStart('\uFEFF');

        public int Write(ParseResult result, TextWriter output, ShowReport report)
        {
            if (result.GetValue(_json))
            {
                output.WriteLine(report.ToJson());
            }
            else
            {
                output.Write(report.ToText());
                if (report.Feedback.Length > 0)
                {
                    output.Write($"\n{report.Feedback}");
                }

                output.WriteLine($"\nStored in {report.Proposal}. Review it with 'netdiff review {report.Document}'.");
            }

            return report.PlacedExitCode;
        }
    }

    private static Option<bool> ForceOption() => new("--force") { Description = "Replace a stored proposal and its decisions" };

    private static Argument<string> Document() => new("document") { Description = "The text file under review" };

    private static Option<string?> EncodingOption() => new("--encoding")
    {
        Description = "The encoding of a file without a byte order mark; by default utf-8",
        HelpName = "name",
    };
}
