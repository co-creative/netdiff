#nullable enable

using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Playground;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>
/// The one predicate of which documentation examples run (design D5), shared by the playground's samples, the site's
/// "Try it" links and DocumentationSnippetTests.
/// </summary>
public sealed class DocumentationExampleTests
{
    [Test]
    public async Task Blocks_are_read_with_their_line_language_arguments_heading_and_title()
    {
        var markdown = "---\ntitle: x\n---\n# Page\n\nText.\n\n## First\n\n```csharp\nvar a = 1;\n```\n\n### Second\n\n~~~cs fragment\nb();\n~~~\n";

        var blocks = DocumentationExample.Blocks(markdown).ToList();

        await Assert.That(blocks.Count).IsEqualTo(2);
        await Assert.That(blocks[0]).IsEqualTo(new DocumentationBlock(10, "csharp", "", "var a = 1;", "First", "Page"));
        await Assert.That(blocks[1]).IsEqualTo(new DocumentationBlock(16, "cs", "fragment", "b();", "Second", "Page"));
    }

    [Test]
    public async Task Crlf_and_lf_pages_give_the_same_blocks()
    {
        var lf = "# Page\n\n## H\n\n```csharp\nConsole.WriteLine(1); // 1\nvar x = 2;\n```\n";

        await Assert.That(DocumentationExample.Blocks(lf.Replace("\n", "\r\n"))).IsEquivalentTo(DocumentationExample.Blocks(lf), CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_longer_fence_holds_a_shorter_one()
    {
        var markdown = "````markdown\n```csharp\nx();\n```\n````\n";

        var block = await Assert.That(DocumentationExample.Blocks(markdown)).HasSingleItem();
        await Assert.That(block.Info).IsEqualTo("markdown");
        await Assert.That(block.Code).IsEqualTo("```csharp\nx();\n```");
    }

    [Test]
    public async Task Headings_inside_a_block_are_code()
    {
        var markdown = "## Real\n\n```text\n# not a heading\n```\n\n```csharp\nx();\n```\n";

        foreach (var block in DocumentationExample.Blocks(markdown))
            await Assert.That(block.Heading).IsEqualTo("Real");
    }

    [Test]
    [Arguments("csharp", "", true)]
    [Arguments("cs", "", true)]
    [Arguments("csharp", "fragment", false)]
    [Arguments("csharp", "title=\"x\" fragment", false)]
    [Arguments("json", "", false)]
    [Arguments("text", "", false)]
    public async Task Only_csharp_blocks_not_marked_fragment_are_compiled(string info, string arguments, bool compiled)
        => await Assert.That(DocumentationExample.IsCompiled(info, arguments)).IsEqualTo(compiled);

    [Test]
    public async Task An_example_runs_when_it_states_its_output()
    {
        await Assert.That(DocumentationExample.IsRunnable("csharp", "", "Console.WriteLine(1); // 1")).IsTrue();
        await Assert.That(DocumentationExample.IsRunnable("csharp", "", "var x = 1;")).IsFalse();
        await Assert.That(DocumentationExample.IsRunnable("csharp", "fragment", "Console.WriteLine(1); // 1")).IsFalse();
    }

    [Test]
    public async Task The_output_comments_are_found()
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

        await Assert.That(DocumentationExample.ExpectedOutput(code)).IsEquivalentTo(["one", "2", "3", "4"], CollectionOrdering.Matching);
    }
}
