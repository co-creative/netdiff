namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>
/// Runs an action after a pause in typing (design D7): each call cancels the one before, so only the last edit of a
/// burst recomputes.
/// </summary>
internal sealed class Pause(int milliseconds = Limits.RecomputePause) : IDisposable
{
    private CancellationTokenSource? _waiting;

    public async Task Then(Func<Task> action)
    {
        if (_waiting is not null)
        {
            await _waiting.CancelAsync();
            _waiting.Dispose();
        }

        _waiting = new CancellationTokenSource();
        var token = _waiting.Token;
        try
        {
            await Task.Delay(milliseconds, token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        await action();
    }

    public void Dispose() => _waiting?.Dispose();
}

/// <summary>Splits a line of a <see cref="DiffLine"/> into pieces inside and outside its inline changes.</summary>
internal static class Inline
{
    public static IEnumerable<(string Text, bool Changed)> Pieces(DiffLine line)
    {
        var at = 0;
        foreach (var change in line.Changes.OrderBy(c => c.Start))
        {
            var start = Math.Clamp(change.Start, at, line.Text.Length);
            var end = Math.Clamp(change.Start + change.Length, start, line.Text.Length);
            if (start > at)
            {
                yield return (line.Text[at..start], false);
            }

            if (end > start)
            {
                yield return (line.Text[start..end], true);
            }

            at = end;
        }

        if (at < line.Text.Length)
        {
            yield return (line.Text[at..], false);
        }
    }
}

/// <summary>ARIA states are text: Blazor writes a true bool as an empty attribute and leaves a false one out.</summary>
internal static class Aria
{
    public static string Bool(bool value) => value ? "true" : "false";
}
