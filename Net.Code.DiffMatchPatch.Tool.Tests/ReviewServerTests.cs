using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

public sealed class ReviewServerTests
{
    private const string Secret = "one two three four";

    private static readonly string ToolFolder = Path.GetFullPath(typeof(ReviewServerTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(metadata => metadata.Key == "ToolFolder").Value!);

    private static async Task WithServerAsync(Func<Uri, HttpClient, Task> test)
    {
        using var workspace = new Workspace();
        workspace.Write("secret-name.md", Secret);
        workspace.Store("secret-name.md", Workspace.Example());
        using var session = ReviewOperation.Open(new ReviewRequest(workspace.PathOf("secret-name.md"), null));
        await using var server = await ReviewServer.StartAsync(session, folder: ToolFolder);
        using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false });
        await test(server.Address, client);
        using var hurry = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        await server.StopAsync(hurry.Token);
    }

    [Test]
    public Task The_page_and_its_files_are_served_under_a_random_path_on_the_loopback_address() => WithServerAsync(async (address, client) =>
    {
        await Assert.That(address.Host).IsEqualTo("127.0.0.1");
        await Assert.That(address.AbsolutePath).Matches("^/[0-9a-f]{32}/$");
        await Assert.That(IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Where(end => end.Port == address.Port).All(end => IPAddress.IsLoopback(end.Address))).IsTrue();

        var page = await client.GetStringAsync(address);
        await Assert.That(page).Contains("secret-name.md");
        foreach (System.Text.RegularExpressions.Match file in Regex.Matches(page, "(?:src|href)=\"([^\"]+\\.(?:js|css))\""))
        {
            using var response = await client.GetAsync(new Uri(address, file.Groups[1].Value));
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(file.Value);
            await Assert.That((await response.Content.ReadAsByteArrayAsync()).Length).IsGreaterThan(100);
        }
    });

    [Test]
    public Task The_page_names_no_other_site_and_forbids_loading_from_one() => WithServerAsync(async (address, client) =>
    {
        using var response = await client.GetAsync(address);
        var page = await response.Content.ReadAsStringAsync();

        await Assert.That(Regex.Matches(page, "(?:src|href)=\"(?:https?:)?//")).IsEmpty();
        var policy = string.Join(";", response.Headers.GetValues("Content-Security-Policy"));
        await Assert.That(policy).Contains("default-src 'none'").And.Contains("connect-src 'self' ws://127.0.0.1:");
        await Assert.That(policy).DoesNotContain("unsafe");
    });

    [Test]
    [Arguments("Host", "example.com")]
    [Arguments("Host", "localhost")]
    [Arguments("Origin", "https://example.com")]
    [Arguments("Origin", "null")]
    public Task A_foreign_host_or_origin_is_refused_without_text(string header, string value) => WithServerAsync(async (address, client) =>
    {
        foreach (var path in new[] { "", "_blazor/negotiate?negotiateVersion=1", "_blazor" })
        {
            using var request = new HttpRequestMessage(path.Contains("negotiate", StringComparison.Ordinal) ? HttpMethod.Post : HttpMethod.Get, new Uri(address, path));
            request.Headers.TryAddWithoutValidation(header, value);
            using var response = await client.SendAsync(request);

            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
            await Assert.That(await response.Content.ReadAsStringAsync()).IsEmpty();
        }
    });

    [Test]
    public Task Without_the_random_path_there_is_nothing() => WithServerAsync(async (address, client) =>
    {
        foreach (var path in new[] { "/", "/app.css", "/_blazor", $"/{new string('0', 32)}/", address.AbsolutePath.TrimEnd('/') })
        {
            using var response = await client.GetAsync(new Uri(address, path));

            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
            await Assert.That(await response.Content.ReadAsStringAsync()).IsEmpty();
        }
    });
}
