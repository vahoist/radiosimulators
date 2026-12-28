using Microsoft.JSInterop;

namespace RadioSimulator.Ui.Radios;

/// <summary>Remembers on this device whether the drawings show the numbers of the buttons.</summary>
public sealed class ButtonNumbers(IJSRuntime js)
{
    private const string StorageKey = "button-numbers";
    private const string Hidden = "hidden";

    private Task? _loading;

    public event Action? Changed;

    public bool AreShown { get; private set; } = true;

    public Task LoadAsync() => _loading ??= ReadAsync();

    public async Task ToggleAsync()
    {
        AreShown = !AreShown;
        Changed?.Invoke();
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", StorageKey, AreShown ? "shown" : Hidden);
        }
        catch (JSException)
        {
            // The choice still works until the page closes.
        }
    }

    private async Task ReadAsync()
    {
        try
        {
            AreShown = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey) != Hidden;
        }
        catch (JSException)
        {
            // Browsers that block storage start with the numbers.
        }
    }
}
