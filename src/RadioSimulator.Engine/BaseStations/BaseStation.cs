using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.BaseStations;

public enum BaseStationState { Off, StartingUp, Ready }

/// <summary>
/// A TETRA base station with one carrier. A carrier has four time slots. The first one is the control channel, where radios
/// register and ask for calls. The other three carry one call each.
/// </summary>
public sealed class BaseStation(BaseStationConfiguration configuration, TimeProvider clock) : IDisposable
{
    /// <summary>This time is ours.</summary>
    public static readonly TimeSpan StartUpTime = TimeSpan.FromSeconds(3);

    private ITimer? _startTimer;

    /// <summary>Something that the user can see may have changed.</summary>
    public event Action? Changed;

    public BaseStationConfiguration Configuration { get; } = configuration;

    public BaseStationState State { get; private set; }

    /// <summary>The station is not a real model, so its power is ours.</summary>
    public const decimal Watts = 25;

    public bool IsReady => State == BaseStationState.Ready;

    /// <summary>Slots 2 to 4. The network gives one of them to each call.</summary>
    public IReadOnlyList<RepeaterSlot> CallSlots { get; } = [new(2), new(3), new(4)];

    public void Switch(bool on)
    {
        if (on == (State != BaseStationState.Off))
        {
            return;
        }
        ClearSlots();
        _startTimer?.Dispose();
        State = on ? BaseStationState.StartingUp : BaseStationState.Off;
        if (on)
        {
            _startTimer = clock.CreateTimer(_ =>
            {
                State = BaseStationState.Ready;
                Changed?.Invoke();
            }, null, StartUpTime, Timeout.InfiniteTimeSpan);
        }
        Changed?.Invoke();
    }

    /// <summary>Whether a call can start now.</summary>
    public bool Admits(Signal call) => FindSlot(call) is not null;

    /// <summary>Gives a slot to a call. The station must admit it.</summary>
    /// <returns>The call that had to make room, or null.</returns>
    internal Signal? StartCall(Signal call)
    {
        var slot = FindSlot(call)!;
        var stopped = slot.Call;
        slot.Start(call);
        Changed?.Invoke();
        return stopped;
    }

    internal void EndCall(Signal call)
    {
        if (CallSlots.FirstOrDefault(slot => slot.Call == call) is { } slot)
        {
            slot.End(clock.CreateTimer(_ =>
            {
                slot.Release();
                Changed?.Invoke();
            }, null, Configuration.CallHangTime, Timeout.InfiniteTimeSpan));
            Changed?.Invoke();
        }
    }

    public void Dispose()
    {
        _startTimer?.Dispose();
        ClearSlots();
    }

    /// <summary>
    /// The slot that is kept for this call, or else a free one. An emergency call doesn't wait: it takes a kept slot, and
    /// then the slot of another call (PT580H Plus user manual, pp. 6–7).
    /// </summary>
    private RepeaterSlot? FindSlot(Signal call)
    {
        if (CallSlots.Any(slot => slot.Call is { } active && Repeater.IsSameCall(active, call)) && !call.IsEmergency)
        {
            return null;
        }
        return CallSlots.FirstOrDefault(slot => slot.LastCall is { } last && Repeater.IsSameCall(last, call))
            ?? CallSlots.FirstOrDefault(slot => slot is { Call: null, LastCall: null })
            ?? (call.IsEmergency
                ? CallSlots.FirstOrDefault(slot => slot.Call is null) ?? CallSlots.FirstOrDefault(slot => !slot.Call!.IsEmergency)
                : null);
    }

    private void ClearSlots()
    {
        foreach (var slot in CallSlots)
        {
            slot.Clear();
        }
    }
}
