using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>What <c>netdiff review</c> was asked.</summary>
internal sealed record ReviewRequest(string Document, string? Other)
{
    public string? Actor { get; init; }

    public bool Force { get; init; }

    public string? Encoding { get; init; }

    /// <summary>"markdown" or "text"; by default the name of the document decides.</summary>
    public string? Format { get; init; }
}

internal static class ReviewOperation
{
    internal const string Markdown = "markdown";

    internal const string PlainText = "text";

    /// <summary>Makes or opens the review and serves its page until the person stops the command.</summary>
    public static async Task<int> RunAsync(ReviewRequest request, TextWriter output, TextWriter error, Action<Uri>? openBrowser, CancellationToken cancellationToken)
    {
        using var session = Open(request);
        await using var server = await StartAsync(session, cancellationToken);
        await output.WriteLineAsync($"Reviewing {request.Document} at {server.Address}");
        await output.FlushAsync(cancellationToken);
        await error.WriteLineAsync("Press Ctrl+C to stop. Every decision is saved when you take it.");
        openBrowser?.Invoke(server.Address);
        try
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }

        // An open page keeps its connection: don't wait for it.
        using var hurry = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        await server.StopAsync(hurry.Token);
        return ExitCodes.Ok;
    }

    /// <summary>The session of a request; two files make a new proposal first.</summary>
    internal static ReviewSession Open(ReviewRequest request, TimeProvider? time = null)
    {
        if (request.Actor is { } name && string.IsNullOrWhiteSpace(name))
        {
            throw new ToolException("The name of --as is empty.");
        }

        if (request is { Force: true, Other: null })
        {
            throw new ToolException("--force replaces the stored proposal with the differences between two files: name the second file.");
        }

        var store = new ProposalStore(request.Document);
        if (request.Other is not null)
        {
            var first = TextDocument.Read(request.Document, request.Encoding);
            var second = TextDocument.Read(request.Other, request.Encoding);
            store.Create(Proposal.FromText(first.Text, second.Text, [], []), request.Force);
        }
        else
        {
            TextDocument.Read(request.Document, request.Encoding);
        }

        return new ReviewSession(store, request.Encoding, request.Actor ?? Environment.UserName, request.Other is null ? TextView.InPlace : TextView.SideBySide, time)
        {
            IsMarkdown = (request.Format ?? FormatOf(request.Document)) == Markdown,
        };
    }

    // Not the content: "#" starts a comment in many files.
    private static string FormatOf(string document) => Path.GetExtension(document).ToUpperInvariant() is ".MD" or ".MARKDOWN" ? Markdown : PlainText;

    private static async Task<ReviewServer> StartAsync(ReviewSession session, CancellationToken cancellationToken)
    {
        try
        {
            return await ReviewServer.StartAsync(session, cancellationToken: cancellationToken);
        }
        catch (IOException e)
        {
            throw new ToolException($"The page cannot be served: {e.Message}", inner: e);
        }
    }
}
