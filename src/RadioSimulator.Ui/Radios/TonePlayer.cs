using System.Text.Json;
using Microsoft.JSInterop;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Ui.Radios;

/// <summary>Plays the radio's tones in the browser, and remembers on this device whether the sound is on.</summary>
public sealed class TonePlayer(IJSRuntime js) : IAsyncDisposable
{
    private const string StorageKey = "sound";
    private const string Off = "off";

    private Task<IJSObjectReference>? _module;

    public bool IsSoundOn { get; private set; } = true;

    /// <summary>Reads the saved choice. Browsers that block storage start with the sound on.</summary>
    public async Task LoadAsync()
    {
        try
        {
            IsSoundOn = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey) != Off;
        }
        catch (JSException)
        {
            IsSoundOn = true;
        }
    }

    public async Task SetSoundAsync(bool on)
    {
        IsSoundOn = on;
        if (!on)
        {
            await PlayContinuouslyAsync(null, 0);
            await SetVoiceVolumeAsync(0);
        }
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", StorageKey, on ? "on" : Off);
        }
        catch (JSException)
        {
            // The choice still works until the page closes.
        }
    }

    /// <param name="volume">From 0 to 1.</param>
    public async Task PlayAsync(RadioTone tone, double volume = 1)
    {
        if (IsSoundOn)
        {
            await (await ModuleAsync()).InvokeVoidAsync("play", NameOf(tone), volume);
        }
    }

    /// <summary>Repeats a tone until this method is called again. Null stops it.</summary>
    public async Task PlayContinuouslyAsync(RadioTone? tone, double volume = 1)
    {
        if (tone is not null && IsSoundOn)
        {
            await (await ModuleAsync()).InvokeVoidAsync("playContinuously", NameOf(tone.Value), volume);
        }
        else if (_module is not null)
        {
            await (await _module).InvokeVoidAsync("stop");
        }
    }

    /// <summary>Plays a recording of a voice. The task ends when the recording ends or is stopped, also when the sound is off.</summary>
    /// <param name="volume">From 0 to 1.</param>
    public async Task PlayVoiceAsync(string file, double volume) =>
        await (await ModuleAsync()).InvokeVoidAsync("playVoice", file, IsSoundOn ? volume : 0);

    public async Task SetVoiceVolumeAsync(double volume)
    {
        if (_module is not null)
        {
            await (await _module).InvokeVoidAsync("setVoiceVolume", IsSoundOn ? volume : 0);
        }
    }

    public async Task StopVoiceAsync()
    {
        if (_module is not null)
        {
            await (await _module).InvokeVoidAsync("stopVoice");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await (await _module).DisposeAsync();
        }
    }

    private Task<IJSObjectReference> ModuleAsync() =>
        _module ??= js.InvokeAsync<IJSObjectReference>("import", "./_content/RadioSimulator.Ui/tones.js").AsTask();

    private static string NameOf(RadioTone tone) => JsonNamingPolicy.CamelCase.ConvertName(tone.ToString());
}
