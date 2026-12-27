using Microsoft.JSInterop;

namespace RadioSimulator.Ui.Tests;

/// <summary>Stands in for files.js and the storage of the browser.</summary>
internal sealed class BrowserStorage : IJSRuntime, IJSObjectReference
{
    public Dictionary<string, string> Texts { get; } = [];

    public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args)
    {
        object? result = null;
        switch (identifier)
        {
            case "import":
                result = this;
                break;
            case "read":
                result = Texts.GetValueOrDefault((string)args![0]!);
                break;
            case "write":
                Texts[(string)args![0]!] = (string)args[1]!;
                break;
        }
        return ValueTask.FromResult((T)result!);
    }

    public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<T>(identifier, args);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
