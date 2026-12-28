namespace Net.Code.DiffMatchPatch.Tool.Mcp;

/// <summary>
/// The review pages a server opened for the person (add-agent-review-loop, design D7), one for a document, until the
/// server stops. An agent never gets an address: the page can accept.
/// </summary>
internal sealed class ReviewPages(McpSettings settings, ILogger<ReviewPages> logger) : IAsyncDisposable
{
    private readonly Dictionary<string, (ReviewSession Session, ReviewServer Server)> _pages = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _turn = new(1);

    /// <summary>Opens the page of a document, once. Gives whether the person has it.</summary>
    public async Task<bool> OpenAsync(string document, string? encoding, CancellationToken cancellationToken)
    {
        if (settings.OpenReview is not { } open)
        {
            return false;
        }

        await _turn.WaitAsync(cancellationToken);
        try
        {
            if (_pages.ContainsKey(document))
            {
                return true;
            }

            var session = ReviewOperation.Open(new ReviewRequest(document, null) { Encoding = encoding });
            try
            {
                var server = await ReviewServer.StartAsync(session, cancellationToken: cancellationToken);
                _pages.Add(document, (session, server));
                open(server.Address);
                return true;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }
        catch (Exception e) when (e is IOException or ToolException)
        {
            // The proposal is stored: the person can still start the review.
            logger.LogWarning("The review page could not be opened: {Message}", e.Message);
            return false;
        }
        finally
        {
            _turn.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var (session, server) in _pages.Values)
        {
            // An open page keeps its connection: don't wait for it.
            using var hurry = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await server.StopAsync(hurry.Token);
            await server.DisposeAsync();
            session.Dispose();
        }

        _pages.Clear();
        _turn.Dispose();
    }
}
