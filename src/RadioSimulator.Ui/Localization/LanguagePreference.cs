using System.Globalization;
using Microsoft.JSInterop;

namespace RadioSimulator.Ui.Localization;

/// <summary>Remembers the chosen interface language on this device.</summary>
public sealed class LanguagePreference(IJSRuntime js)
{
    private const string StorageKey = "interface-language";

    /// <summary>Applies the language. Call this before the app starts, so that its texts are loaded.</summary>
    public async Task ApplyAsync()
    {
        var language = InterfaceLanguages.Choose(await ReadAsync(), CultureInfo.CurrentUICulture);

        CultureInfo.DefaultThreadCurrentCulture = language;
        CultureInfo.DefaultThreadCurrentUICulture = language;
        await js.SetValueAsync("document.documentElement.lang", language.Name);
    }

    public ValueTask SaveAsync(CultureInfo language) =>
        js.InvokeVoidAsync("localStorage.setItem", StorageKey, language.Name);

    private async Task<string?> ReadAsync()
    {
        try
        {
            return await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
        }
        catch (JSException)
        {
            // The browser blocks storage, so there is no saved choice.
            return null;
        }
    }
}
