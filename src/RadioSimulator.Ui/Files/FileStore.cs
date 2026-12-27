using Microsoft.JSInterop;

namespace RadioSimulator.Ui.Files;

/// <summary>Keeps texts in the browser's storage, and gives them to the user as files.</summary>
public sealed class FileStore(IJSRuntime js) : IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;

    /// <exception cref="JSException">The browser blocks its storage.</exception>
    public async Task<string?> ReadAsync(string key) =>
        await (await ModuleAsync()).InvokeAsync<string?>("read", key);

    /// <exception cref="JSException">The browser blocks its storage, or it is full.</exception>
    public async Task WriteAsync(string key, string text) =>
        await (await ModuleAsync()).InvokeVoidAsync("write", key, text);

    public async Task DownloadAsync(string fileName, string text) =>
        await (await ModuleAsync()).InvokeVoidAsync("download", fileName, text);

    public async Task<bool> CanShareAsync() => await (await ModuleAsync()).InvokeAsync<bool>("canShare");

    public async Task ShareAsync(string fileName, string text) =>
        await (await ModuleAsync()).InvokeVoidAsync("share", fileName, text);

    /// <summary>Calls <paramref name="receiver"/> with the name and text of each file that the user drops on the page.</summary>
    /// <returns>Dispose it to stop listening.</returns>
    public async Task<IJSObjectReference> ListenForDropsAsync<T>(DotNetObjectReference<T> receiver) where T : class =>
        await (await ModuleAsync()).InvokeAsync<IJSObjectReference>("listenForDrops", receiver);

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await (await _module).DisposeAsync();
        }
    }

    private Task<IJSObjectReference> ModuleAsync() =>
        _module ??= js.InvokeAsync<IJSObjectReference>("import", "./_content/RadioSimulator.Ui/files.js").AsTask();
}
