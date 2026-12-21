#nullable enable
extern alias site;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CoCreative.DocSite;
using Net.Code.DiffMatchPatch.Playground;
using TryItExtension = site::Net.Code.DiffMatchPatch.Site.TryItExtension;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>
/// The site's "Try it" links (design D11): exactly the playground's Code samples, each opening its own sample, with an
/// encoder (CoCreative.DocSite's) that agrees with the playground's. The site is built from docs/ by the site host's
/// extension without the playground, as a build that does not publish it would be, and must still pass its link check.
/// </summary>
public sealed partial class TryItLinkTests : IDisposable
{
    private readonly DirectoryInfo _output = Directory.CreateTempSubdirectory("dmp-site-");

    [Test]
    public async Task The_try_it_links_are_the_code_samples_each_opening_its_own()
    {
        var exitCode = DocSite.Run([FindDocs(), _output.FullName, "--version", "1.2.3"], new TryItExtension());

        await Assert.That(exitCode).IsEqualTo(0);
        var links = Directory.EnumerateFiles(_output.FullName, "*.html", SearchOption.AllDirectories)
            .SelectMany(file => TryIt().Matches(File.ReadAllText(file)).Select(match => WebUtility.HtmlDecode(match.Groups["href"].Value)))
            .ToList();
        foreach (var link in links)
            await Assert.That(link).StartsWith("playground/?code=");
        var opened = links.Select(link => PlaygroundLink.Parse(link["playground/".Length..])).ToList();
        foreach (var state in opened)
            await Assert.That(state.Mode).IsEqualTo(PlaygroundMode.Code);
        await Assert.That(opened.Select(state => state.Code.Sample!).Order(StringComparer.Ordinal)).IsEquivalentTo(Samples.All.Select(sample => sample.Name).Order(StringComparer.Ordinal), CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_site_and_the_playground_encode_code_alike()
    {
        foreach (var sample in Samples.All)
        {
            await Assert.That(SiteCodeBlock.CodeQuery(sample.Code.Replace("\n", "\r\n"))).IsEqualTo("?code=" + PlaygroundLink.Encode(sample.Code));
        }
    }

    public void Dispose()
    {
        try { _output.Delete(recursive: true); } catch (IOException) { }
    }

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

    [GeneratedRegex("<a class=\"try\" href=\"(?<href>[^\"]+)\"")]
    private static partial Regex TryIt();
}
