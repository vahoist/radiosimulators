using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Repeaters;

public enum RepeaterState
{
    Off,

    /// <summary>All the lights flash (service manual MN001437A01-AH, front panel lights).</summary>
    StartingUp,

    /// <summary>It doesn't transmit until a radio wakes it (CPS 2.4.1.1).</summary>
    Asleep,

    Awake,
}

/// <summary>A repeater that is switched on and off, sleeps, wakes up, and keeps a slot for the answer.</summary>
public sealed class Repeater(RepeaterModel model, RepeaterConfiguration configuration, TimeProvider clock) : IDisposable
{
    /// <summary>The manuals give no time, so this one is ours.</summary>
    public static readonly TimeSpan StartUpTime = TimeSpan.FromSeconds(3);

    private ITimer? _stateTimer;

    /// <summary>Something that the user can see may have changed.</summary>
    public event Action? Changed;

    public RepeaterModel Model { get; } = model;

    public RepeaterConfiguration Configuration { get; } = configuration;

    /// <summary>The power of its transmitter.</summary>
    public decimal Watts => Air.Range.WattsOf(Model.Bands, Configuration.TxFrequencyMhz, Configuration.Power);

    public RepeaterState State { get; private set; }

    /// <summary>Slot 1 and slot 2. Each one carries its own call.</summary>
    public IReadOnlyList<RepeaterSlot> Slots { get; } = [new(1), new(2)];

    /// <summary>The repeater can work with radios.</summary>
    public bool IsReady => State is RepeaterState.Asleep or RepeaterState.Awake;

    public void Switch(bool on)
    {
        if (on == (State != RepeaterState.Off))
        {
            return;
        }
        ClearSlots();
        State = on ? RepeaterState.StartingUp : RepeaterState.Off;
        SetStateTimer(on ? StartUpTime : null, RepeaterState.Asleep);
        Changed?.Invoke();
    }

    /// <summary>A radio asks a sleeping repeater to transmit.</summary>
    public void Wake()
    {
        if (State == RepeaterState.Asleep)
        {
            State = RepeaterState.Awake;
            WaitForRadios();
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Whether a call can start in its slot now. During the hang time only members of the last call can
    /// (CPS 2.4.1.18–20). That an alarm doesn't have to wait for the hang time is our own choice.
    /// </summary>
    public bool Admits(Signal call)
    {
        var slot = SlotOf(call);
        return slot.Call is null && (slot.LastCall is null || call.IsEmergency || IsSameCall(slot.LastCall, call));
    }

    internal void StartCall(Signal call)
    {
        State = RepeaterState.Awake;
        SetStateTimer(null, default);
        SlotOf(call).Start(call);
        Changed?.Invoke();
    }

    internal void EndCall(Signal call)
    {
        var slot = SlotOf(call);
        var hangTime = call.IsEmergency ? Configuration.EmergencyCallHangTime
            : call.Target!.CallType == CallType.Private ? Configuration.PrivateCallHangTime
            : Configuration.GroupCallHangTime;
        slot.End(clock.CreateTimer(_ =>
        {
            slot.Release();
            Changed?.Invoke();
        }, null, hangTime, Timeout.InfiniteTimeSpan));
        WaitForRadios();
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _stateTimer?.Dispose();
        ClearSlots();
    }

    private RepeaterSlot SlotOf(Signal call) => Slots[call.Digital!.TimeSlot!.Value - 1];

    internal static bool IsSameCall(Signal last, Signal next)
    {
        var (one, two) = (last.Target!, next.Target!);
        return one.CallType == two.CallType && (one.CallType == CallType.Private
            ? (one.CallerId, one.CalledId) == (two.CallerId, two.CalledId) || (one.CallerId, one.CalledId) == (two.CalledId, two.CallerId)
            : one.CalledId == two.CalledId);
    }

    /// <summary>The inactivity timer runs while no radio talks in either slot (CPS 2.4.1.1).</summary>
    private void WaitForRadios()
    {
        if (Slots.All(slot => slot.Call is null))
        {
            SetStateTimer(Configuration.InactivityTimer, RepeaterState.Asleep);
        }
    }

    private void SetStateTimer(TimeSpan? time, RepeaterState next)
    {
        _stateTimer?.Dispose();
        _stateTimer = time is null ? null : clock.CreateTimer(_ =>
        {
            State = next;
            ClearSlots();
            Changed?.Invoke();
        }, null, time.Value, Timeout.InfiniteTimeSpan);
    }

    private void ClearSlots()
    {
        foreach (var slot in Slots)
        {
            slot.Clear();
        }
    }
}

/// <summary>A time slot of a repeater or a TETRA base station, which carries one call.</summary>
public sealed class RepeaterSlot(int number)
{
    private ITimer? _hangTimer;

    public int Number => number;

    /// <summary>The call that the repeater sends on now, or null.</summary>
    public Signal? Call { get; private set; }

    /// <summary>The call that the slot is still kept for, or null.</summary>
    public Signal? LastCall { get; private set; }

    /// <summary>
    /// Whether the transmit light is on. The repeater transmits until its inactivity timer ends (CPS 2.4.1.1).
    /// That an unused slot stays dark is our own reading, because the manuals don't say it.
    /// </summary>
    public bool IsTransmitting { get; private set; }

    internal void Start(Signal call)
    {
        _hangTimer?.Dispose();
        (Call, LastCall, IsTransmitting) = (call, null, true);
    }

    internal void End(ITimer hangTimer)
    {
        (LastCall, Call, _hangTimer) = (Call, null, hangTimer);
    }

    internal void Release() => LastCall = null;

    internal void Clear()
    {
        _hangTimer?.Dispose();
        (Call, LastCall, IsTransmitting) = (null, null, false);
    }
}
