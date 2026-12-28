using System.Text;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

public sealed class ApplyTests
{
    [Test]
    public async Task A_pending_change_is_named_and_the_document_stays()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", "one two three four");
        workspace.Store("contract.md", Workspace.Example().AcceptIntent("i1"));

        var (exitCode, output, error) = await Workspace.RunAsync("apply", path);

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(output).IsEmpty();
        await Assert.That(error).Contains("c3").And.Contains("FOUR").And.Contains("--partial");
        await Assert.That(workspace.Read("contract.md")).IsEqualTo("one two three four");
    }

    [Test]
    public async Task Partial_leaves_pending_changes_out()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", "one two three four");
        workspace.Store("a.md", Workspace.Example().AcceptIntent("i1"));

        var (exitCode, output, _) = await Workspace.RunAsync("apply", path, "--partial");

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output).Contains("2 changes accepted").And.Contains("1 still to decide");
        await Assert.That(workspace.Read("a.md")).IsEqualTo("1 two 3 four");
    }

    [Test]
    public async Task Output_leaves_the_document_as_it_is()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", "one two three four");
        workspace.Store("a.md", Workspace.Example().AcceptIntent("i1").Accept("c3"));

        var (exitCode, _, _) = await Workspace.RunAsync("apply", path, "--output", workspace.PathOf("b.md"));

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That((workspace.Read("a.md"), workspace.Read("b.md"))).IsEqualTo(("one two three four", "1 two 3 FOUR"));
    }

    [Test]
    public async Task A_changed_document_is_refused_even_partially()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", "one two three four, edited");
        workspace.Store("a.md", Workspace.Example().AcceptIntent("i1").Accept("c3"));

        foreach (string[] options in new string[][] { [], ["--partial"], ["--output", workspace.PathOf("b.md")] })
        {
            var (exitCode, _, error) = await Workspace.RunAsync(["apply", path, .. options]);

            await Assert.That(exitCode).IsEqualTo(1);
            await Assert.That(error).Contains("rebase").And.Contains("netdiff review");
        }

        await Assert.That(workspace.Read("a.md")).IsEqualTo("one two three four, edited");
        await Assert.That(workspace.Files).IsEquivalentTo(["a.md", "a.md.proposal.json"]);
    }

    [Test]
    public async Task Applying_twice_writes_once()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", "one two three four");
        workspace.Store("a.md", Workspace.Example().AcceptIntent("i1").Reject("c3"));

        await Assert.That((await Workspace.RunAsync("apply", path)).ExitCode).IsEqualTo(0);
        var (exitCode, _, error) = await Workspace.RunAsync("apply", path);

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(error).Contains("already has the accepted changes");
    }

    [Test]
    public async Task Only_the_bytes_of_the_change_differ_in_a_windows_file()
    {
        using var workspace = new Workspace();
        const string Text = "é one\r\ntwo\nthree\r\nfour\r\n";
        byte[] Bytes(string text) => [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(text)];
        var path = workspace.Write("a.md", Bytes(Text));
        workspace.Store("a.md", Proposal.FromChanges(Text, [], [new ProposedChange("c1", null, 2, 3, "ONE")]).Accept("c1"));

        await Assert.That((await Workspace.RunAsync("apply", path)).ExitCode).IsEqualTo(0);

        await Assert.That(await File.ReadAllBytesAsync(path)).IsEquivalentTo(Bytes(Text.Replace("one", "ONE", StringComparison.Ordinal)));
    }
}
