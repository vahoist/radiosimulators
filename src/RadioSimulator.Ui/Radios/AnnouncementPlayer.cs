using Microsoft.JSInterop;
using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Ui.Radios;

/// <summary>Speaks announcements with a voice that is installed on the user's device.</summary>
public sealed class AnnouncementPlayer(IJSRuntime js, TonePlayer tones) : IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;

    /// <param name="volume">From 0 to 1.</param>
    /// <returns>False when the device has no voice for the language, so the user can only read the text.</returns>
    public async Task<bool> SpeakAsync(string text, RadioLanguage language, double volume)
    {
        _module ??= js.InvokeAsync<IJSObjectReference>("import", "./_content/RadioSimulator.Ui/speech.js").AsTask();
        return await (await _module).InvokeAsync<bool>("speak", text, language.Code(), tones.IsSoundOn ? volume : 0);
    }

    public async Task StopAsync()
    {
        if (_module is not null)
        {
            await (await _module).InvokeVoidAsync("stop");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await (await _module).DisposeAsync();
        }
    }
}
