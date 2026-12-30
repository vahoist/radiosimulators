using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Tests.Labs;

public class LabMessageTests
{
    private readonly TestLab _lab = new();

    [Fact]
    public void Hp785_radios_send_messages_through_a_repeater()
    {
        var (one, two) = (_lab.Add("HP785", "hytera-hp785.json", 1, 9), _lab.Add("HP785", "hytera-hp785.json", 2, 10));
        one.Radio.SelectZone(1);
        two.Radio.SelectZone(1);
        Send();
        Assert.Equal(NoticeKind.MessageNotSent, one.Radio.Notice!.Kind);

        _lab.Lab.AddNewRepeater("Repeater {0}");
        _lab.Clock.Advance(Repeater.StartUpTime);
        Send();
        Assert.Equal("G", Assert.Single(two.Radio.Inbox).Text);

        void Send()
        {
            Choose(one, 3, 0, 0);
            Type(one, RadioKey.Digit4, RadioKey.MenuOk);
        }
    }

    /// <summary>Opens the menu and selects one row after another.</summary>
    private static void Choose(LabRadio radio, params int[] path)
    {
        radio.Radio.CloseMenu();
        Type(radio, [RadioKey.MenuOk, .. path.SelectMany(index => Enumerable.Repeat(RadioKey.Down, index).Append(RadioKey.MenuOk))]);
    }

    private static void Type(LabRadio radio, params RadioKey[] keys)
    {
        foreach (var key in keys)
        {
            radio.Radio.PressKey(key);
            radio.Radio.ReleaseKey(key);
        }
    }
}
