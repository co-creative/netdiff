using Microsoft.JSInterop;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>What a Visual mode text editor (<c>createText</c> in <c>wwwroot/js/editor.js</c>) calls in .NET: its text changed.</summary>
public sealed class TextEditorBridge(Func<string, Task> textChanged)
{
    [JSInvokable]
    public Task TextChanged(string text) => textChanged(text);
}
