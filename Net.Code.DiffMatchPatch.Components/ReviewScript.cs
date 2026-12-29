using Microsoft.JSInterop;

namespace Net.Code.DiffMatchPatch.Components;

/// <summary>Where the keyboard goes when a change is chosen: nowhere for a button that is used again and again.</summary>
public enum ReviewFocus
{
    Nothing,
    Change,
    Card,
}

/// <summary>
/// The components' script (<c>wwwroot/review.js</c>): it places the cards beside their changes, scrolls to a change and
/// handles the keyboard. Everything is a help, not a need: a page that went away or refuses it is not an error.
/// </summary>
/// <param name="js">The browser.</param>
/// <param name="bar">Selects what covers the top of the window.</param>
public sealed class ReviewScript(IJSRuntime js, string bar) : IAsyncDisposable
{
    private Task<IJSObjectReference>? _started;

    /// <summary>Starts it, once the page is drawn.</summary>
    /// <param name="page">Has a method <c>Move</c> that takes 1 for the next change and -1 for the previous (Alt+Down, Alt+Up).</param>
    public Task StartAsync<TPage>(DotNetObjectReference<TPage> page)
        where TPage : class
    {
        _started = Start();
        return Try(_ => ValueTask.CompletedTask);

        async Task<IJSObjectReference> Start()
        {
            await using var module = await js.InvokeAsync<IJSObjectReference>("import", "./_content/Net.Code.DiffMatchPatch.Components/review.js");
            return await module.InvokeAsync<IJSObjectReference>("start", page, bar);
        }
    }

    /// <summary>Brings a change into view: about a third from the top when asked to scroll, else only when it is not well in view.</summary>
    public Task ShowAsync(string change, bool scroll, ReviewFocus focus) => Try(started => started.InvokeVoidAsync("show", change, scroll, focus.ToString().ToLowerInvariant()));

    /// <summary>Keeps the keyboard in the card of a change when the button that was used is gone.</summary>
    public Task KeepAsync(string change) => Try(started => started.InvokeVoidAsync("keep", change));

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Try(started => started.InvokeVoidAsync("stop"));
        await Try(started => started.DisposeAsync());
    }

    private async Task Try(Func<IJSObjectReference, ValueTask> action)
    {
        if (_started is null)
        {
            return;
        }

        try
        {
            await action(await _started);
        }
        catch (Exception e) when (e is JSException or JSDisconnectedException or OperationCanceledException or ObjectDisposedException)
        {
        }
    }
}
