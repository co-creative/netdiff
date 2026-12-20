#nullable enable
extern alias site;

using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Net.Code.DiffMatchPatch.Playground;
using Xunit;
using SiteBuilder = site::Net.Code.DiffMatchPatch.Site.SiteBuilder;
using SiteCodeBlockRenderer = site::Net.Code.DiffMatchPatch.Site.SiteCodeBlockRenderer;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>
/// The site's "Try it" links (design D11): exactly the playground's Code samples, each opening its own sample, with an
/// encoder that agrees with the playground's. The site is built from docs/ without the playground, as a build that
/// does not publish it would be, and must still pass its link check.
/// </summary>
public sealed partial class TryItLinkTests : IDisposable
{
    private readonly DirectoryInfo _output = Directory.CreateTempSubdirectory("dmp-site-");

    [Fact]
    public void The_try_it_links_are_the_code_samples_each_opening_its_own()
    {
        var result = SiteBuilder.Build(FindDocs(), _output.FullName, version: "1.2.3");

        Assert.Empty(result.Errors);
        var links = Directory.EnumerateFiles(_output.FullName, "*.html", SearchOption.AllDirectories)
            .SelectMany(file => TryIt().Matches(File.ReadAllText(file)).Select(match => WebUtility.HtmlDecode(match.Groups["href"].Value)))
            .ToList();
        Assert.All(links, link => Assert.StartsWith("playground/?code=", link));
        var opened = links.Select(link => PlaygroundLink.Parse(link["playground/".Length..])).ToList();
        Assert.All(opened, state => Assert.Equal(PlaygroundMode.Code, state.Mode));
        Assert.Equal(
            Samples.All.Select(sample => sample.Name).Order(StringComparer.Ordinal),
            opened.Select(state => state.Code.Sample!).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_site_and_the_playground_encode_code_alike()
    {
        foreach (var sample in Samples.All)
        {
            Assert.Equal("?code=" + PlaygroundLink.Encode(sample.Code), SiteCodeBlockRenderer.PlaygroundQuery(sample.Code.Replace("\n", "\r\n")));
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
