using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>A Code sample: one runnable C# example of a documentation page.</summary>
/// <param name="Name">Stable name for share links: the page and the heading above the example, such as <c>merge/conflicts</c>.</param>
/// <param name="Title">The page's title and that heading, for the sample list.</param>
/// <param name="Page">The page's path under docs/, such as <c>MERGE.md</c>.</param>
/// <param name="Line">The line of the example's opening fence in the page (1-based).</param>
/// <param name="Code">The code, with <c>\n</c> line endings and a final line ending.</param>
internal sealed record Sample(string Name, string Title, string Page, int Line, string Code);

/// <summary>The tabs of the Visual mode.</summary>
public enum VisualTab
{
    Diff,
    Patch,
    Merge,
    Review,
}

/// <summary>
/// A Visual sample: the texts of one tab. Diff uses <see cref="A"/> and <see cref="B"/>; Patch <see cref="A"/>,
/// <see cref="B"/> and <see cref="C"/> (the text to patch); Merge <see cref="A"/> (base), <see cref="B"/> (ours) and
/// <see cref="C"/> (theirs); Review <see cref="A"/> (base) and <see cref="B"/> (the agent's edits as JSON).
/// </summary>
public sealed record VisualSample(VisualTab Tab, string Name, string Title, string A, string B, string C = "");

/// <summary>
/// The playground's samples. Code samples are the C# examples of the documentation pages (embedded from docs/) that
/// DocumentationSnippetTests runs (design D5). Visual samples are a few texts per tab; the Review tab's are its scenarios,
/// then the cases of the agent-edit corpus (embedded from the tests' corpus): real answers of agents, failures included.
/// </summary>
internal static partial class Samples
{
    /// <summary>The order of the pages in the sample list: the reading order of the site. Other pages follow by name.</summary>
    private static readonly string[] PageOrder =
    [
        "QUICKSTART.md", "index.md", "DIFFS.md", "CLEANUP.md", "PATCHES.md", "FUZZY_PATCHING.md", "CHANGE_SETS.md",
        "MERGE.md", "RENDERING.md", "FORMATS.md", "REVIEW.md", "AGENT_EDITS.md", "REVIEW_BRIEF.md", "REVIEW_REBASE.md",
    ];

    private static readonly Lazy<IReadOnlyList<Sample>> LoadedCode = new(LoadCode);
    private static readonly Lazy<IReadOnlyList<VisualSample>> LoadedVisual = new(LoadVisual);

    public static IReadOnlyList<Sample> All => LoadedCode.Value;

    /// <summary>The Code sample shown when the address names none.</summary>
    public static Sample Default => All[0];

    public static Sample? Find(string? name) => All.FirstOrDefault(sample => sample.Name == name);

    /// <summary>The Code sample whose code is exactly this text (line endings aside), if any.</summary>
    public static Sample? Matching(string code)
    {
        var normalized = Normalize(code);
        return All.FirstOrDefault(sample => sample.Code == normalized);
    }

    public static IReadOnlyList<VisualSample> Visual => LoadedVisual.Value;

    public static IEnumerable<VisualSample> VisualFor(VisualTab tab) => Visual.Where(sample => sample.Tab == tab);

    public static VisualSample DefaultFor(VisualTab tab) => VisualFor(tab).First();

    public static VisualSample? FindVisual(VisualTab tab, string? name) => VisualFor(tab).FirstOrDefault(sample => sample.Name == name);

    /// <summary>Code with <c>\n</c> line endings and one final line ending, as samples are compared and encoded.</summary>
    public static string Normalize(string code) => code.ReplaceLineEndings("\n").TrimEnd('\n') + "\n";

    private static List<Sample> LoadCode()
    {
        const string prefix = "docs/";
        return [.. Resources(prefix)
            .Select(name => name[prefix.Length..].Replace('\\', '/'))
            .OrderBy(page => Array.IndexOf(PageOrder, page) is var i and >= 0 ? i : PageOrder.Length)
            .ThenBy(page => page, StringComparer.Ordinal)
            .SelectMany(page => FromPage(page, ReadText(Resource(prefix, page))))];
    }

    /// <summary>The runnable examples of one Markdown page, in order.</summary>
    internal static IEnumerable<Sample> FromPage(string page, string markdown)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var pageName = Path.GetFileNameWithoutExtension(page);
        foreach (var block in DocumentationExample.Blocks(markdown))
        {
            if (!DocumentationExample.IsRunnable(block.Info, block.Arguments, block.Code))
            {
                continue;
            }

            var name = Slug(pageName) + (block.Heading.Length > 0 ? "/" + Slug(block.Heading) : string.Empty);
            var unique = name;
            for (var n = 2; !names.Add(unique); n++)
            {
                unique = $"{name}-{n}";
            }

            var title = block.Title.Length > 0 ? block.Title : pageName;
            yield return new Sample(unique, block.Heading.Length > 0 ? $"{title}: {block.Heading}" : title, page, block.Line, Normalize(block.Code));
        }
    }

    private static List<VisualSample> LoadVisual()
    {
        List<VisualSample> samples =
        [
            new(VisualTab.Diff, "fox", "Two sentences",
                "The quick brown fox jumps over the lazy dog.",
                "The quick red fox leaps over the lazy dogs."),
            new(VisualTab.Diff, "paragraphs", "A paragraph rewritten",
                "Diff, match and patch work on plain text.\nA diff lists what is equal, deleted and inserted.\nA patch carries context, so it applies to text that has changed.\n",
                "Diff, match and patch work on plain text.\nA diff lists the parts that are equal, deleted or inserted.\nA patch carries a little context, so it still applies to text that has changed since.\nMerge combines two edited versions.\n"),
            new(VisualTab.Patch, "fox", "Patch a changed text",
                "The quick brown fox jumps over the lazy dog.",
                "The quick red fox jumps over the lazy dog.",
                "The quick brown fox jumps over the sleeping cat."),
            new(VisualTab.Patch, "drift", "A patch that has to move",
                "Hamlet: Do you see yonder cloud that's almost in shape like a camel?\nPolonius: By the mass, and 'tis like a camel, indeed.\n",
                "Hamlet: Do you see the cloud over there that's almost the shape of a camel?\nPolonius: By golly, it is like a camel, indeed.\n",
                "ACT III, SCENE II.\n\nHamlet: Do you see yonder cloud that's almost in shape of a camel?\nPolonius: By the mass, and 'tis like a camel, indeed.\n"),
            new(VisualTab.Merge, "lines", "Two edits, one conflict",
                "a\nb\nc\nd\ne\n",
                "A\nb\nc\nD1\ne\n",
                "a\nb\nC\nD2\ne\n"),
            new(VisualTab.Merge, "clean", "Edits that do not clash",
                "Dear customer,\nThe invoice is due in 30 days.\nKind regards\n",
                "Dear Customer,\nThe invoice is due in 30 days.\nKind regards\n",
                "Dear customer,\nThe invoice is due in 45 days.\nKind regards,\nAccounts\n"),
        ];
        samples.AddRange(ReviewScenarios.All.Select(scenario => new VisualSample(VisualTab.Review, scenario.Name, scenario.Title, scenario.Base, scenario.Edits)));
        samples.AddRange(ReviewSamples());
        return samples;
    }

    /// <summary>The cases of the agent-edit corpus: the base text and the agent's edits as recorded.</summary>
    /// <remarks>The title names the task and the model that answered, so the answers to one task can be told apart.</remarks>
    private static IEnumerable<VisualSample> ReviewSamples()
    {
        const string prefix = "corpus/";
        foreach (var resource in Resources(prefix).Order(StringComparer.Ordinal))
        {
            using var document = JsonDocument.Parse(ReadText(resource));
            var root = document.RootElement;
            if (!root.TryGetProperty("agentEdits", out var edits) || !root.TryGetProperty("base", out var baseText))
            {
                continue;
            }

            var name = Path.GetFileNameWithoutExtension(resource[prefix.Length..]);
            var instruction = root.TryGetProperty("instruction", out var text) ? text.GetString() : null;
            yield return new VisualSample(VisualTab.Review, name, CorpusTitle(name, instruction), baseText.GetString()!, Indent(edits));
        }
    }

    private static string CorpusTitle(string name, string? instruction)
    {
        var model = name[(name.LastIndexOf('.') + 1)..];
        var task = instruction ?? name;
        return $"{(task.Length > 70 ? task[..67].TrimEnd() + "…" : task)} ({model})";
    }

    /// <summary>JSON as a person would type it: indented, without escapes that are not needed.</summary>
    internal static JsonWriterOptions Indented { get; } = new() { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static string Indent(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Indent(document.RootElement);
    }

    // The agent's document as it would type it: indented, keys in their order.
    private static string Indent(JsonElement element)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, Indented))
        {
            element.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(buffer.ToArray()).ReplaceLineEndings("\n") + "\n";
    }

    // The resource of a page: its name has the separator of the machine that built the playground.
    private static string Resource(string prefix, string page)
        => Resources(prefix).First(name => name[prefix.Length..].Replace('\\', '/') == page);

    private static IEnumerable<string> Resources(string prefix)
        => typeof(Samples).Assembly.GetManifestResourceNames().Where(name => name.StartsWith(prefix, StringComparison.Ordinal));

    private static string Slug(string text) => NotSlug().Replace(text.ToLowerInvariant(), "-").Trim('-');

    // Line endings as the editor gives them, so an unchanged sample compares equal on every checkout.
    private static string ReadText(string resource)
    {
        using var stream = typeof(Samples).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The playground has no embedded resource '{resource}'.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NotSlug();
}
