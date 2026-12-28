using System.Text;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

/// <summary>A folder of a test's own, with the command line run in it.</summary>
public sealed class Workspace : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("netdiff-tests-").FullName;

    public string Folder => _folder;

    public string PathOf(string name) => Path.Combine(_folder, name);

    public string Write(string name, string text) => Write(name, Encoding.UTF8.GetBytes(text));

    public string Write(string name, byte[] bytes)
    {
        File.WriteAllBytes(PathOf(name), bytes);
        return PathOf(name);
    }

    public string Read(string name) => File.ReadAllText(PathOf(name));

    public string[] Files => [.. Directory.GetFiles(_folder).Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];

    internal ProposalStore Store(string document, Proposal proposal)
    {
        var store = new ProposalStore(PathOf(document));
        store.Create(proposal, force: true);
        return store;
    }

    internal static Task<(int ExitCode, string Output, string Error)> RunAsync(params string[] args) => RunWithInputAsync("", args);

    internal static async Task<(int ExitCode, string Output, string Error)> RunWithInputAsync(string text, params string[] args)
    {
        using var input = new StringReader(text);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await NetdiffCommand.RunAsync(args, output, error, input, _ => { });
        return (exitCode, output.ToString(), error.ToString());
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>"one two three four" with two changes of one reason and one without a reason.</summary>
    internal static Proposal Example(string text = "one two three four", Cohesion cohesion = Cohesion.Divisible) => Proposal.FromChanges(
        text,
        [new Intent("i1", "Use digits") { Rationale = "Shorter", Cohesion = cohesion }],
        [
            new ProposedChange("c1", "i1", text.IndexOf("one", StringComparison.Ordinal), 3, "1"),
            new ProposedChange("c2", "i1", text.IndexOf("three", StringComparison.Ordinal), 5, "3"),
            new ProposedChange("c3", null, text.IndexOf("four", StringComparison.Ordinal), 4, "FOUR"),
        ]);
}
