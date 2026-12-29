using CoCreative.DocSite;

namespace Net.Code.DiffMatchPatch.Site;

/// <summary>
/// Shows a screenshot in the theme of the site: a page has the light and the dark picture next to each other, in an
/// element with the class <c>screenshot</c>. The hidden one is not loaded (<c>loading="lazy"</c>).
/// </summary>
internal sealed class ScreenshotExtension : ISiteExtension
{
    public string? Stylesheet => """

        .screenshot { display: block; margin: 1.5rem 0; }
        .screenshot img { display: block; width: 100%; height: auto; border-radius: 10px; border: 1px solid var(--line); box-shadow: var(--shadow); }
        .screenshot.phone { max-width: 20rem; }
        .screenshot .dark, [data-theme="dark"] .screenshot .light { display: none; }
        [data-theme="dark"] .screenshot .dark { display: block; }

        """;
}
