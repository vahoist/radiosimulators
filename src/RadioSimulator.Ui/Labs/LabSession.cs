using RadioSimulator.Engine.Labs;

namespace RadioSimulator.Ui.Labs;

/// <summary>The lab of this visit. It stays alive while the user looks at other pages.</summary>
public sealed class LabSession(TimeProvider clock)
{
    public Lab Lab { get; } = new(clock);

    /// <summary>The radio that the user works with, or null when the lab is empty.</summary>
    public LabRadio? Selected
    {
        get => field is not null && Lab.Radios.Contains(field) ? field : Lab.Radios.FirstOrDefault();
        set;
    }
}
