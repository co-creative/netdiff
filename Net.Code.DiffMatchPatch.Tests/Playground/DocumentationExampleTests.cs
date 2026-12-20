#nullable enable

using System.Linq;
using Net.Code.DiffMatchPatch.Playground;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>
/// The one predicate of which documentation examples run (design D5), shared by the playground's samples, the site's
/// "Try it" links and DocumentationSnippetTests.
/// </summary>
public sealed class DocumentationExampleTests
{
    [Fact]
    public void Blocks_are_read_with_their_line_language_arguments_heading_and_title()
    {
        var markdown = "---\ntitle: x\n---\n# Page\n\nText.\n\n## First\n\n```csharp\nvar a = 1;\n```\n\n### Second\n\n~~~cs fragment\nb();\n~~~\n";

        var blocks = DocumentationExample.Blocks(markdown).ToList();

        Assert.Equal(2, blocks.Count);
        Assert.Equal(new DocumentationBlock(10, "csharp", "", "var a = 1;", "First", "Page"), blocks[0]);
        Assert.Equal(new DocumentationBlock(16, "cs", "fragment", "b();", "Second", "Page"), blocks[1]);
    }

    [Fact]
    public void Crlf_and_lf_pages_give_the_same_blocks()
    {
        var lf = "# Page\n\n## H\n\n```csharp\nConsole.WriteLine(1); // 1\nvar x = 2;\n```\n";

        Assert.Equal(DocumentationExample.Blocks(lf), DocumentationExample.Blocks(lf.Replace("\n", "\r\n")));
    }

    [Fact]
    public void A_longer_fence_holds_a_shorter_one()
    {
        var markdown = "````markdown\n```csharp\nx();\n```\n````\n";

        var block = Assert.Single(DocumentationExample.Blocks(markdown));
        Assert.Equal("markdown", block.Info);
        Assert.Equal("```csharp\nx();\n```", block.Code);
    }

    [Fact]
    public void Headings_inside_a_block_are_code()
    {
        var markdown = "## Real\n\n```text\n# not a heading\n```\n\n```csharp\nx();\n```\n";

        Assert.All(DocumentationExample.Blocks(markdown), block => Assert.Equal("Real", block.Heading));
    }

    [Theory]
    [InlineData("csharp", "", true)]
    [InlineData("cs", "", true)]
    [InlineData("csharp", "fragment", false)]
    [InlineData("csharp", "title=\"x\" fragment", false)]
    [InlineData("json", "", false)]
    [InlineData("text", "", false)]
    public void Only_csharp_blocks_not_marked_fragment_are_compiled(string info, string arguments, bool compiled)
        => Assert.Equal(compiled, DocumentationExample.IsCompiled(info, arguments));

    [Fact]
    public void An_example_runs_when_it_states_its_output()
    {
        Assert.True(DocumentationExample.IsRunnable("csharp", "", "Console.WriteLine(1); // 1"));
        Assert.False(DocumentationExample.IsRunnable("csharp", "", "var x = 1;"));
        Assert.False(DocumentationExample.IsRunnable("csharp", "fragment", "Console.WriteLine(1); // 1"));
    }

    [Fact]
    public void The_output_comments_are_found()
    {
        var code = """
            Console.WriteLine(1); // one
            foreach (var x in new[] { 2, 3 })
            {
                Console.WriteLine(x);
            }
            // 2
            // 3

            // A remark before code, not output.
            Console.Write("4\n");
            // 4
            """;

        Assert.Equal(["one", "2", "3", "4"], DocumentationExample.ExpectedOutput(code));
    }
}
