namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>
/// Looks every second whether the document or the proposal changed, and then refreshes the session. Asking the file
/// system works everywhere; its notifications do not (network folders, editors that replace the file).
/// </summary>
internal sealed class FileWatch(ReviewSession session, TimeSpan? interval = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval ?? TimeSpan.FromSeconds(1));
        var seen = Stamp();
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (Stamp() is var stamp && stamp != seen)
                {
                    seen = stamp;
                    await session.RefreshAsync();
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private ((DateTime, long), (DateTime, long)) Stamp() => (Stamp(session.Document), Stamp(session.ProposalPath));

    private static (DateTime, long) Stamp(string path)
    {
        try
        {
            var file = new FileInfo(path);
            file = file.ResolveLinkTarget(returnFinalTarget: true) as FileInfo ?? file;
            return file.Exists ? (file.LastWriteTimeUtc, file.Length) : default;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return default;
        }
    }
}
