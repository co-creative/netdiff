using Microsoft.JSInterop;

namespace Net.Code.DiffMatchPatch.Components;

/// <summary>The components' script (<c>wwwroot/review.js</c>), loaded when it is first used.</summary>
public sealed class ReviewScript(IJSRuntime js) : IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;

    /// <summary>Scrolls to an element, if it is on the page, and gives it the keyboard focus when asked.</summary>
    public async Task RevealAsync(string elementId, bool focus = false)
    {
        try
        {
            var module = await (_module ??= js.InvokeAsync<IJSObjectReference>("import", "./_content/Net.Code.DiffMatchPatch.Components/review.js").AsTask());
            await module.InvokeVoidAsync("reveal", elementId, focus);
        }
        catch (Exception e) when (e is JSException or JSDisconnectedException or OperationCanceledException)
        {
            // Scrolling is a help, not a need: the page went away or refused it.
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_module is { IsCompletedSuccessfully: true })
        {
            try
            {
                await _module.Result.DisposeAsync();
            }
            catch (Exception e) when (e is JSException or JSDisconnectedException or OperationCanceledException)
            {
            }
        }
    }
}
