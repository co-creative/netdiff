#nullable enable

using System;
using System.IO;
using System.Linq;
using Markdig;
using Markdig.Syntax;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Review;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The playground's samples: the runnable examples of docs/ (design D5), and texts per Visual tab.</summary>
public sealed class SamplesTests
{
    [Fact]
    public void A_sample_is_named_after_its_page_and_the_heading_above_it()
    {
        var page = "# Merge\n\n## Conflicts and resolution\n\n```csharp\nConsole.WriteLine(1); // 1\n```\n";

        var sample = Assert.Single(Samples.FromPage("MERGE.md", page));

        Assert.Equal("merge/conflicts-and-resolution", sample.Name);
        Assert.Equal("Merge: Conflicts and resolution", sample.Title);
        Assert.Equal("MERGE.md", sample.Page);
        Assert.Equal(5, sample.Line);
        Assert.Equal("Console.WriteLine(1); // 1\n", sample.Code);
    }

    [Fact]
    public void Further_examples_under_one_heading_are_numbered()
    {
        var page = "## Same\n\n```csharp\nConsole.WriteLine(1); // 1\n```\n\n```csharp\nConsole.WriteLine(2); // 2\n```\n\n```csharp\nConsole.WriteLine(3); // 3\n```\n";

        Assert.Equal(["page/same", "page/same-2", "page/same-3"], Samples.FromPage("PAGE.md", page).Select(sample => sample.Name));
    }

    [Fact]
    public void Fragments_and_examples_without_output_are_not_samples()
    {
        var page = "## H\n\n```csharp fragment\nConsole.WriteLine(1); // 1\n```\n\n```csharp\nvar x = 1;\n```\n\n```json\n{}\n```\n";

        Assert.Empty(Samples.FromPage("PAGE.md", page));
    }

    [Fact]
    public void Crlf_and_lf_pages_give_the_same_samples()
    {
        var page = "# P\n\n## H\n\n```csharp\nvar x = 1;\nConsole.WriteLine(x); // 1\n```\n";

        Assert.Equal(Samples.FromPage("P.md", page), Samples.FromPage("P.md", page.Replace("\n", "\r\n")));
    }

    [Fact]
    public void The_code_samples_are_the_examples_DocumentationSnippetTests_runs()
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

        Assert.NotEmpty(Samples.All);
        Assert.Equal(run, samples);
    }

    [Fact]
    public void Sample_names_are_unique_and_the_quick_start_comes_first()
    {
        Assert.Equal(Samples.All.Count, Samples.All.Select(sample => sample.Name).Distinct().Count());
        Assert.Equal("QUICKSTART.md", Samples.Default.Page);
    }

    [Fact]
    public void A_sample_is_found_by_name_and_by_its_code()
    {
        var sample = Samples.All[^1];

        Assert.Same(sample, Samples.Find(sample.Name));
        Assert.Same(sample, Samples.Matching(sample.Code.Replace("\n", "\r\n")));
        Assert.Null(Samples.Find("no/such-sample"));
        Assert.Null(Samples.Matching(sample.Code + "// changed\n"));
    }

    [Theory]
    [InlineData("Diff")]
    [InlineData("Patch")]
    [InlineData("Merge")]
    [InlineData("Review")]
    public void Every_visual_tab_has_a_sample(string name)
    {
        var tab = Enum.Parse<VisualTab>(name);
        var sample = Samples.DefaultFor(tab);

        Assert.Equal(tab, sample.Tab);
        Assert.NotEmpty(sample.A);
        Assert.Same(sample, Samples.FindVisual(tab, sample.Name));
    }

    [Fact]
    public void The_review_samples_are_the_agent_edit_corpus_cases()
    {
        var corpus = Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Corpus", "AgentEdits"), "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => name != "expected")
            .Order(StringComparer.Ordinal);

        Assert.Equal(corpus, Samples.VisualFor(VisualTab.Review).Select(sample => sample.Name));
        Assert.All(Samples.VisualFor(VisualTab.Review), sample => Assert.False(AgentEditJson.Parse(sample.B).HasErrors, sample.Name));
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
