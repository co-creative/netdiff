using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.StaticWebAssets;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging.Console;
using Net.Code.DiffMatchPatch.Tool.Pages;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>
/// Serves the review page to this machine only (add-review-app, design D9): on the loopback address, on a free port, under
/// a random path. Every request needs that path and this server's <c>Host</c>, and no other site's <c>Origin</c>.
/// </summary>
internal sealed class ReviewServer : IAsyncDisposable
{
    private readonly WebApplication _app;

    private ReviewServer(WebApplication app, Uri address)
    {
        _app = app;
        Address = address;
    }

    /// <summary>The page, with its secret path.</summary>
    public Uri Address { get; }

    /// <summary>Starts the server.</summary>
    /// <param name="session">The review.</param>
    /// <param name="watchInterval">How often to look at the files; null for the default.</param>
    /// <param name="folder">The folder with the tool's static files; null for the tool's own.</param>
    /// <param name="cancellationToken">Stops the start.</param>
    public static async Task<ReviewServer> StartAsync(ReviewSession session, TimeSpan? watchInterval = null, string? folder = null, CancellationToken cancellationToken = default)
    {
        const string Tool = "Net.Code.DiffMatchPatch.Tool";
        folder ??= AppContext.BaseDirectory;
        // Not the current folder: a tool runs anywhere, its files are beside it.
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ApplicationName = Tool, ContentRootPath = folder, WebRootPath = Path.Combine(folder, "wwwroot"), EnvironmentName = Environments.Production });
        builder.Configuration.Sources.Clear(); // no settings from the environment, such as another address to listen on
        builder.Configuration.AddInMemoryCollection();
        if (Path.Combine(folder, $"{Tool}.staticwebassets.runtime.json") is var sources && File.Exists(sources))
        {
            // Built, not published: the static files are still in their projects.
            builder.Configuration[WebHostDefaults.StaticWebAssetsKey] = sources;
            StaticWebAssetsLoader.UseStaticWebAssets(builder.Environment, builder.Configuration);
        }

        builder.Logging.ClearProviders();
        builder.Logging.AddConsole().SetMinimumLevel(LogLevel.Error);
        builder.Services.Configure<ConsoleLoggerOptions>(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.WebHost.ConfigureKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http1));
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider(); // nothing outlives the session
        builder.Services.AddRazorComponents().AddInteractiveServerComponents()
            .AddHubOptions(options => options.MaximumReceiveMessageSize = 4 * 1024 * 1024); // a rewritten change can be long
        builder.Services.AddSingleton(session);
        builder.Services.AddHostedService(_ => new FileWatch(session, watchInterval));

        var app = builder.Build();
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        Uri? address = null;
        app.Use((context, next) => Guard(context, next, address, token));
        app.UsePathBase("/" + token);
        app.UseRouting();
        app.UseAntiforgery();
        app.MapStaticAssets(Path.Combine(folder, $"{Tool}.staticwebassets.endpoints.json"));
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
        try
        {
            await app.StartAsync(cancellationToken);
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }

        address = new Uri(string.Create(CultureInfo.InvariantCulture, $"http://127.0.0.1:{new Uri(app.Urls.Single()).Port}/{token}/"));
        return new ReviewServer(app, address);
    }

    public Task StopAsync(CancellationToken cancellationToken) => _app.StopAsync(cancellationToken);

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static Task Guard(HttpContext context, RequestDelegate next, Uri? address, string token)
    {
        var request = context.Request;
        if (address is null
            || !string.Equals(request.Host.Value, address.Authority, StringComparison.OrdinalIgnoreCase)
            || request.Headers.Origin is { Count: > 0 } origin && (origin.Count > 1 || !string.Equals(origin[0], address.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        var path = (request.Path.Value ?? "").Split('/', 3);
        if (path.Length < 3 || !CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(path[1]), System.Text.Encoding.UTF8.GetBytes(token)))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.CacheControl = "no-store";
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            headers.ContentSecurityPolicy = $"default-src 'none'; script-src 'self'; style-src 'self'; img-src data:; connect-src 'self' ws://{address.Authority}; base-uri 'self'; form-action 'none'; frame-ancestors 'none'";
            return Task.CompletedTask;
        });
        return next(context);
    }
}
