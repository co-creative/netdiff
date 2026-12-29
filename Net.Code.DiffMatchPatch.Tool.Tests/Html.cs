using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Net.Code.DiffMatchPatch.Tool.Pages;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

/// <summary>The HTML of the page and its parts, without a browser.</summary>
internal static class Html
{
    // Rendering without a browser calls no script.
    private sealed class NoScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException();
    }

    public static Task<string> PageAsync(ReviewSession session) => RenderAsync<ReviewPage>([], services => services.AddSingleton(session));

    public static Task<string> OfAsync<TComponent>(params (string Name, object? Value)[] parameters)
        where TComponent : IComponent
        => RenderAsync<TComponent>(parameters, _ => { });

    private static async Task<string> RenderAsync<TComponent>((string Name, object? Value)[] parameters, Action<IServiceCollection> add)
        where TComponent : IComponent
    {
        var collection = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoScript>();
        add(collection);
        await using var services = collection.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var view = ParameterView.FromDictionary(parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value));
        return await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<TComponent>(view)).ToHtmlString());
    }
}
