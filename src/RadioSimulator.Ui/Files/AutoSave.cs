using Microsoft.JSInterop;

namespace RadioSimulator.Ui.Files;

/// <summary>Keeps one text in the browser. It waits for a short pause after the last change, and skips equal texts.</summary>
/// <param name="read">Gives the text of this moment.</param>
public sealed class AutoSave(FileStore files, TimeProvider clock, string key, Func<string> read)
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(0.5);

    private string? _saved;
    private ITimer? _timer;

    /// <summary>False when the browser blocks its storage.</summary>
    public bool IsSaved { get; private set; } = true;

    /// <returns>The text of the last visit, or null.</returns>
    public async Task<string?> LoadAsync()
    {
        try
        {
            return _saved = await files.ReadAsync(key);
        }
        catch (JSException)
        {
            IsSaved = false;
            return null;
        }
    }

    public void Start()
    {
        _timer ??= clock.CreateTimer(_ => _ = SaveAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _timer.Change(Pause, Timeout.InfiniteTimeSpan);
    }

    private async Task SaveAsync()
    {
        var text = read();
        if (text == _saved)
        {
            return;
        }

        try
        {
            await files.WriteAsync(key, text);
            _saved = text;
            IsSaved = true;
        }
        catch (JSException)
        {
            IsSaved = false;
        }
    }
}
