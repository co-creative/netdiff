#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Markdig;
using Markdig.Syntax;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The playground's samples: the runnable examples of docs/ (design D5), and texts per Visual tab.</summary>
public sealed class SamplesTests
{
    [Test]
    public async Task A_sample_is_named_after_its_page_and_the_heading_above_it()
    {
        var page = "# Merge\n\n## Conflicts and resolution\n\n```csharp\nConsole.WriteLine(1); // 1\n```\n";

        var sample = await Assert.That(Samples.FromPage("MERGE.md", page)).HasSingleItem();

        await Assert.That(sample.Name).IsEqualTo("merge/conflicts-and-resolution");
        await Assert.That(sample.Title).IsEqualTo("Merge: Conflicts and resolution");
        await Assert.That(sample.Page).IsEqualTo("MERGE.md");
        await Assert.That(sample.Line).IsEqualTo(5);
        await Assert.That(sample.Code).IsEqualTo("Console.WriteLine(1); // 1\n");
    }

    [Test]
    public async Task Further_examples_under_one_heading_are_numbered()
    {
        var page = "## Same\n\n```csharp\nConsole.WriteLine(1); // 1\n```\n\n```csharp\nConsole.WriteLine(2); // 2\n```\n\n```csharp\nConsole.WriteLine(3); // 3\n```\n";

        await Assert.That(Samples.FromPage("PAGE.md", page).Select(sample => sample.Name)).IsEquivalentTo(["page/same", "page/same-2", "page/same-3"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Fragments_and_examples_without_output_are_not_samples()
    {
        var page = "## H\n\n```csharp fragment\nConsole.WriteLine(1); // 1\n```\n\n```csharp\nvar x = 1;\n```\n\n```json\n{}\n```\n";

        await Assert.That(Samples.FromPage("PAGE.md", page)).IsEmpty();
    }

    [Test]
    public async Task Crlf_and_lf_pages_give_the_same_samples()
    {
        var page = "# P\n\n## H\n\n```csharp\nvar x = 1;\nConsole.WriteLine(x); // 1\n```\n";

        await Assert.That(Samples.FromPage("P.md", page.Replace("\n", "\r\n"))).IsEquivalentTo(Samples.FromPage("P.md", page), CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_code_samples_are_the_examples_DocumentationSnippetTests_runs()
    {
        var docs = FindDocs();
        var pipeline = new MarkdownPipelineBuilder().UseYamlFrontMatter().Build();
        var run = Directory.EnumerateFiles(docs, "*.md", SearchOption.AllDirectories)
            .SelectMany(path =>
            {
                var page = Path.GetRelativePath(docs, path).Replace('\\', '/');
                return Markdown.Parse(File.ReadAllText(path), pipeline).Descendants<FencedCodeBlock>()
                    .Where(block => DocumentationExample.IsCompiled(block.Info ?? "", block.Arguments ?? "")
                        && DocumentationSnippetTestsExpectedOutput(block.Lines.ToString()).Length > 0)
                    .Select(block => $"{page}:{block.Line + 1}:{Samples.Normalize(block.Lines.ToString())}");
            })
            .Order(StringComparer.Ordinal);

        var samples = Samples.All.Select(sample => $"{sample.Page}:{sample.Line}:{sample.Code}").Order(StringComparer.Ordinal);

        await Assert.That(Samples.All).IsNotEmpty();
        await Assert.That(samples).IsEquivalentTo(run, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Sample_names_are_unique_and_the_quick_start_comes_first()
    {
        await Assert.That(Samples.All.Select(sample => sample.Name).Distinct().Count()).IsEqualTo(Samples.All.Count);
        await Assert.That(Samples.Default.Page).IsEqualTo("QUICKSTART.md");
    }

    [Test]
    public async Task A_sample_is_found_by_name_and_by_its_code()
    {
        var sample = Samples.All[^1];

        await Assert.That(Samples.Find(sample.Name)).IsSameReferenceAs(sample);
        await Assert.That(Samples.Matching(sample.Code.Replace("\n", "\r\n"))).IsSameReferenceAs(sample);
        await Assert.That(Samples.Find("no/such-sample")).IsNull();
        await Assert.That(Samples.Matching(sample.Code + "// changed\n")).IsNull();
    }

    [Test]
    [Arguments("Diff")]
    [Arguments("Patch")]
    [Arguments("Merge")]
    [Arguments("Review")]
    public async Task Every_visual_tab_has_a_sample(string name)
    {
        var tab = Enum.Parse<VisualTab>(name);
        var sample = Samples.DefaultFor(tab);

        await Assert.That(sample.Tab).IsEqualTo(tab);
        await Assert.That(sample.A).IsNotEmpty();
        await Assert.That(Samples.FindVisual(tab, sample.Name)).IsSameReferenceAs(sample);
    }

    [Test]
    public async Task The_review_samples_are_the_scenarios_then_the_agent_edit_corpus_cases()
    {
        var corpus = Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Corpus", "AgentEdits"), "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => name != "expected")
            .Order(StringComparer.Ordinal);

        await Assert.That(Samples.VisualFor(VisualTab.Review).Select(sample => (string?)sample.Name)).IsEquivalentTo(ReviewScenarios.All.Select(scenario => (string?)scenario.Name).Concat(corpus), CollectionOrdering.Matching);
        await Assert.That(Samples.VisualFor(VisualTab.Review).Select(sample => sample.Title).Distinct().Count()).IsEqualTo(Samples.VisualFor(VisualTab.Review).Count());
        await Assert.That(Samples.VisualFor(VisualTab.Review)).All(sample => !(AgentEditJson.Parse(sample.B).HasErrors));
    }

    // DocumentationSnippetTests' own rule, called the way that test calls it.
    private static string[] DocumentationSnippetTestsExpectedOutput(string code)
        => [.. Net.Code.DiffMatchPatch.Tests.Documentation.DocumentationSnippetTests.ExpectedOutput(code)];

    private static string FindDocs()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var docs = Path.Combine(folder.FullName, "docs");
            if (File.Exists(Path.Combine(docs, "site.json")))
            {
                return docs;
            }
        }

        throw new DirectoryNotFoundException("The docs folder was not found above the test output folder.");
    }
}
