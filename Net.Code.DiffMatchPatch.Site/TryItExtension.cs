using CoCreative.DocSite;
using Net.Code.DiffMatchPatch.Playground;

namespace Net.Code.DiffMatchPatch.Site;

/// <summary>
/// Keeps the "Try it" link only on the examples the playground runs: the rule of DocumentationExample.cs (design D5 of
/// add-playground: C#, not marked <c>fragment</c>, and stating what it prints), which the playground's samples and
/// DocumentationSnippetTests use too, so the three agree.
/// </summary>
internal sealed class TryItExtension : ISiteExtension
{
    public string? RenderCodeBlock(SiteCodeBlock block)
    {
        if (block.TryIt is not null && !DocumentationExample.IsRunnable(block.Language ?? string.Empty, block.Arguments, block.Code))
        {
            block.TryIt = null;
        }

        return null;
    }
}
