using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using static RadioSimulator.Engine.Radios.RadioKey;

namespace RadioSimulator.Engine.Tests.Radios;

/// <summary>"Keypad guide" is the DP4801 Ex full keypad user guide, and "R7 guide" is MN007848A01-AL.</summary>
public class MenuTests
{
    private const string Section = "Section";

    [Fact, Trait(Section, "Keypad guide, p. 10")]
    public void Menu_ok_opens_and_selects_and_back_goes_one_level_up()
    {
        var radio = Started();

        Type(radio, MenuOk);
        Assert.Equal([MenuItem.Zone, MenuItem.Contacts, MenuItem.Scan, MenuItem.Utilities], Labels(radio));
        Type(radio, Up, MenuOk);
        Assert.Equal(MenuItem.Utilities, radio.Menu!.Title);
        Type(radio, Back);
        Assert.Null(radio.Menu!.Title);
        Assert.Equal(3, radio.Menu.SelectedIndex);
        Type(radio, Back);
        Assert.Null(radio.Menu);
        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact, Trait(Section, "Keypad guide, p. 10")]
    public void Holding_back_returns_to_the_home_screen()
    {
        var (test, radio) = Test();
        Open(radio, MenuItem.Utilities, MenuItem.RadioSettings, MenuItem.Power);

        radio.PressKey(Back);
        test.Clock.Advance(radio.Configuration.Buttons.LongPress);

        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact, Trait(Section, "CPS 2.9.1.2")]
    public void The_menu_closes_after_its_hang_time_without_a_key()
    {
        var (test, radio) = Test();
        Type(radio, MenuOk);
        test.Clock.Advance(TimeSpan.FromSeconds(9));
        Type(radio, Down);
        test.Clock.Advance(TimeSpan.FromSeconds(9));
        Assert.Equal(RadioState.Menu, radio.State);

        test.Clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact, Trait(Section, "Keypad guide, p. 104")]
    public void The_menu_timer_can_be_changed_in_the_menu()
    {
        var (test, radio) = Test();
        Open(radio, MenuItem.Utilities, MenuItem.RadioSettings, MenuItem.MenuTimer, MenuOption.NeverCloses);

        test.Clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal(RadioState.Menu, radio.State);
        Assert.Equal(MenuOption.NeverCloses, Assert.Single(radio.Menu!.Rows, row => row.IsChecked).Label);
    }

    [Fact, Trait(Section, "CPS 2.9")]
    public void Items_that_the_configuration_hides_do_not_appear()
    {
        var radio = Started(("menu", """{ "items": ["contacts"] }"""));

        Type(radio, MenuOk);

        Assert.Equal([MenuItem.Contacts], Labels(radio));
    }

    [Fact, Trait(Section, "Keypad guide, pp. 22–23")]
    public void Zone_shows_the_current_zone_and_selects_another()
    {
        var (test, radio) = Test();
        radio.TurnChannelKnob(5);
        Open(radio, MenuItem.Zone);
        Assert.Equal([new("Direct", true), new("Repeater")], radio.Menu!.Rows.Select(row => new MenuRow(row.Label, row.IsChecked)));

        Type(radio, Down, MenuOk);

        Assert.Equal("Repeater", radio.Zone.Name);
        Assert.Equal("Listen only", radio.Channel!.Name);
        Assert.Equal(new Notice(NoticeKind.ZoneSelected, "Repeater"), radio.Notice);
        Assert.Equal(RadioState.Idle, radio.State);
        test.Clock.Advance(Radio.NoticeTime);
        Assert.Null(radio.Notice);
    }

    [Fact, Trait(Section, "Keypad guide, pp. 11, 22–23")]
    public void Letters_find_a_name()
    {
        var (test, radio) = Test();
        Open(radio, MenuItem.Contacts);

        // S is the fourth letter of key 7, after P, Q and R.
        Type(radio, Digit7, Digit7, Digit7, Digit7, Digit8);
        Assert.Equal("ST", radio.Menu!.Search);
        Assert.Equal("Student 1", Selected(radio));

        Type(radio, Star, Star);
        test.Clock.Advance(Radio.LetterTime);
        Type(radio, Digit3);
        test.Clock.Advance(Radio.LetterTime);
        Type(radio, Digit3);
        Assert.Equal("DD", radio.Menu.Search);
    }

    [Fact, Trait(Section, "Keypad guide, p. 50")]
    public void Contacts_are_in_alphabetical_order_and_ptt_calls_the_marked_one()
    {
        var (test, radio) = Test();
        Open(radio, MenuItem.Contacts);
        Assert.Equal(["Class", "Everyone", "Group A", "Student 1", "Student 2"], Labels(radio));

        Type(radio, Up);
        radio.Press(ControlKind.Ptt);

        Assert.Equal("Student 2", radio.Transmission!.Contact!.Name);
        Assert.Null(radio.Menu);
        radio.Release(ControlKind.Ptt);
        test.Clock.Advance(radio.Configuration.General.PrivateCallHangTime);
        radio.Press(ControlKind.Ptt);
        Assert.Equal("Class", radio.Transmission!.Contact!.Name);
    }

    [Fact]
    public void An_analogue_channel_has_no_contact_to_call()
    {
        var radio = Started();
        radio.TurnChannelKnob(TestRadio.AnalogueChannel);
        Open(radio, MenuItem.Contacts);

        radio.Press(ControlKind.Ptt);

        Assert.Null(radio.Transmission!.Contact);
    }

    [Fact, Trait(Section, "Keypad guide, p. 48")]
    public void Scan_is_switched_in_the_menu()
    {
        var (_, radio) = Test();
        Open(radio, MenuItem.Scan, MenuItem.ScanState, MenuOption.TurnOn);
        Assert.True(radio.IsScanning);
        Assert.Equal(NoticeKind.ScanOn, radio.Notice!.Kind);

        Open(radio, MenuItem.Scan, MenuItem.ScanState, MenuOption.TurnOff);
        Assert.False(radio.IsScanning);
        Assert.Equal(NoticeKind.ScanOff, radio.Notice!.Kind);
    }

    [Fact, Trait(Section, "Keypad guide, p. 38")]
    public void Talkaround_is_switched_in_the_menu()
    {
        var radio = Started();
        radio.SelectZone(1);

        Open(radio, MenuItem.Utilities, MenuItem.RadioSettings, MenuItem.Talkaround, MenuOption.Enabled);

        Assert.True(radio.IsTalkaround(radio.Channel!));
        Assert.True(Assert.Single(radio.Menu!.Rows).IsChecked);
    }

    [Fact, Trait(Section, "CPS 2.9.8.4")]
    public void Power_is_chosen_in_the_menu()
    {
        var radio = Started();

        Open(radio, MenuItem.Utilities, MenuItem.RadioSettings, MenuItem.Power, PowerLevel.Low);

        Assert.Equal(PowerLevel.Low, radio.PowerOf(radio.Channel!));
        Assert.Equal(PowerLevel.Low, Assert.Single(radio.Menu!.Rows, row => row.IsChecked).Label);
    }

    [Theory, Trait(Section, "CPS 2.9.8.12")]
    [InlineData(1, Squelch.Normal)]
    [InlineData(TestRadio.AnalogueChannel, Squelch.Tight)]
    public void Squelch_is_chosen_only_on_an_analogue_channel(int position, Squelch expected)
    {
        var radio = Started();
        radio.TurnChannelKnob(position);

        Open(radio, MenuItem.Utilities, MenuItem.RadioSettings, MenuItem.Squelch, Squelch.Tight);

        Assert.Equal(expected, radio.SquelchOf(radio.Channel!));
    }

    [Fact, Trait(Section, "Keypad guide, pp. 95–97")]
    public void Each_tone_can_be_switched_off()
    {
        var (test, radio) = Test();
        Open(radio, MenuItem.Utilities, MenuItem.RadioSettings, MenuItem.TonesAlerts, MenuItem.TalkPermit);
        Type(radio, Down, MenuOk, Down, MenuOk);
        Type(radio, Back, Back, Back, Back);
        var tones = new List<RadioTone>();
        radio.ToneSounded += tones.Add;

        Type(radio, MenuOk, Back);
        radio.Press(ControlKind.Ptt);
        radio.Release(ControlKind.Ptt);
        radio.TurnVolumeKnob(0);
        radio.TurnVolumeKnob(5);
        test.Clock.Advance(Radio.StartUpTime);

        Assert.Empty(tones);
        Assert.False(radio.IsTalkPermitToneOn || radio.IsKeypadToneOn || radio.IsPowerUpToneOn);
    }

    [Fact, Trait(Section, "Keypad guide, p. 101")]
    public void The_led_and_the_language_are_changed_in_the_menu()
    {
        var radio = Started();
        Open(radio, MenuItem.Utilities, MenuItem.RadioSettings, MenuItem.LedIndicator, MenuOption.Enabled);
        radio.CloseMenu();
        Open(radio, MenuItem.Utilities, MenuItem.RadioSettings, MenuItem.Languages, RadioLanguage.Uk);

        radio.Press(ControlKind.Ptt);

        Assert.Null(radio.Led);
        Assert.Equal(RadioLanguage.Uk, radio.Language);
    }

    [Fact, Trait(Section, "Keypad guide, p. 111")]
    public void My_id_shows_the_alias_and_the_id()
    {
        var radio = Started();

        Open(radio, MenuItem.Utilities, MenuItem.RadioInfo, MenuItem.MyId);

        Assert.Equal(["Student 3", "3"], Labels(radio));
    }

    [Fact, Trait(Section, "Keypad guide, p. 100; R7 guide 11.7")]
    public void The_keypad_is_locked_in_the_menu_and_unlocked_with_menu_and_star()
    {
        var radio = Started();
        Open(radio, MenuItem.Utilities, MenuItem.RadioSettings, MenuItem.KeypadLock);
        Assert.True(radio.IsKeypadLocked);
        Assert.Equal(RadioState.Idle, radio.State);

        Type(radio, MenuOk, Down, Star);
        Assert.True(radio.IsKeypadLocked);
        Type(radio, MenuOk, Star);

        Assert.False(radio.IsKeypadLocked);
        Type(radio, MenuOk);
        Assert.Equal(RadioState.Menu, radio.State);
    }

    [Fact]
    public void A_locked_keypad_locks_p1_and_p2_but_the_lock_button_still_unlocks()
    {
        var (test, radio) = Test();
        Hold(ControlKind.P1);
        Assert.True(radio.IsKeypadLocked);

        radio.Press(ControlKind.P2);
        radio.Release(ControlKind.P2);
        Assert.Null(radio.Menu);
        Assert.Equal(NoticeKind.KeypadLocked, radio.Notice!.Kind);

        Hold(ControlKind.P1);
        Assert.False(radio.IsKeypadLocked);

        void Hold(ControlKind control)
        {
            radio.Press(control);
            test.Clock.Advance(radio.Configuration.Buttons.LongPress);
            radio.Release(control);
        }
    }

    [Fact, Trait(Section, "CPS 2.6.2.1")]
    public void Programmed_buttons_open_the_zones_and_the_contacts()
    {
        var radio = Started();

        radio.Press(ControlKind.P1);
        radio.Release(ControlKind.P1);
        Assert.Equal(MenuItem.Zone, radio.Menu!.Title);
        radio.Press(ControlKind.P2);
        radio.Release(ControlKind.P2);
        Assert.Equal(MenuItem.Contacts, radio.Menu!.Title);

        Type(radio, Back);
        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact, Trait(Section, "Keypad guide, pp. 91–92; R7 guide 11.11.1")]
    public void The_keypad_enters_the_password()
    {
        var test = new TestRadio("DP4800e", "student-3.json", ("general.password", "\"9870\""));
        var radio = test.Start();

        Type(radio, Digit1, Digit2, Digit3, Digit4);
        Assert.Equal(NoticeKind.WrongPassword, radio.Notice!.Kind);
        Type(radio, Digit9, Digit8, Digit1, Star, Digit7);
        Assert.Equal(3, radio.EnteredDigits);
        Type(radio, Digit0);

        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact, Trait(Section, "R7 guide 11.11.1")]
    public void Three_wrong_passwords_lock_the_radio()
    {
        var radio = new TestRadio("DP4800e", "student-3.json", ("general.password", "\"9870\"")).Start();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            Type(radio, Digit1, Digit2, Digit3, Digit4);
        }

        Assert.Equal(RadioState.Locked, radio.State);
    }

    [Fact, Trait(Section, "R7 guide, chapter 9")]
    public void Number_keys_and_arrows_choose_an_icon()
    {
        var radio = StartedR7();
        Type(radio, MenuOk, Digit2);
        Assert.Equal(MenuItem.Contacts, radio.Menu!.Title);

        Type(radio, Back, Down);
        Assert.Equal(MenuItem.Contacts, Selected(radio));
        Type(radio, Left, Left);
        Assert.Equal(MenuItem.Utilities, Selected(radio));
        Type(radio, Up);
        Assert.Equal(MenuItem.Zone, Selected(radio));
    }

    [Fact, Trait(Section, "R7 guide 10.3.4")]
    public void A_number_on_the_home_screen_selects_a_channel()
    {
        var radio = StartedR7();

        Type(radio, Digit4, MenuOk);
        Assert.Equal("Student 2", radio.Channel!.Name);
        Type(radio, Digit9, MenuOk);
        Assert.Equal("Student 2", radio.Channel!.Name);
        Assert.Equal(RadioState.Idle, radio.State);
        Assert.Equal("", radio.DialedNumber);
    }

    [Fact]
    public void An_unfinished_channel_number_disappears()
    {
        var test = new TestRadio("R7 with keypad", "student-3.json");
        var radio = test.Start();
        Type(radio, Digit1, Digit2, Star);
        Assert.Equal("1", radio.DialedNumber);

        test.Clock.Advance(Radio.DialTime);

        Assert.Equal("", radio.DialedNumber);
    }

    [Fact, Trait(Section, "R7 guide 11.11.1")]
    public void A_wrong_password_lights_the_led_yellow()
    {
        var radio = new TestRadio("R7 with keypad", "student-3.json", ("general.password", "\"9870\"")).Start();

        Type(radio, Digit1, Digit2, Digit3, Digit4);

        Assert.Equal(LedState.WrongPassword, radio.Led!.State);
    }

    [Fact, Trait(Section, "Keypad guide, p. 25")]
    public void The_display_tells_that_a_private_call_ended()
    {
        var radio = Started();
        radio.StartReceiving(new(CallType.Private, 1));

        radio.StopReceiving();

        Assert.Equal(NoticeKind.CallEnded, radio.Notice!.Kind);
    }

    [Fact]
    public void A_call_closes_the_menu()
    {
        var radio = Started();
        Type(radio, MenuOk);

        radio.StartReceiving(new(CallType.Group, 1, GroupId: 100));

        Assert.Equal(RadioState.Receiving, radio.State);
        Assert.Null(radio.Menu);
    }

    [Fact]
    public void The_knob_goes_through_the_channels_of_the_zone()
    {
        var radio = Started();

        Assert.Equal(5, radio.KnobPositions);
        Assert.Throws<ArgumentOutOfRangeException>(() => radio.TurnChannelKnob(6));
    }

    [Fact]
    public void A_radio_without_a_keypad_has_no_keys() =>
        Assert.Throws<ArgumentException>(() => TestRadio.Started().PressKey(MenuOk));

    [Fact]
    public void Every_item_of_every_menu_opens()
    {
        foreach (var model in RadioModels.All.Where(model => model.Menu.Count > 0))
        {
            Visit(model, model.Menu, []);
        }

        static void Visit(RadioModel model, IReadOnlyList<MenuEntry> entries, object[] path)
        {
            foreach (var entry in entries)
            {
                object[] full = [.. path, entry.Item];
                Open(new TestRadio(model.Name, "student-3.json").Start(), full);
                Visit(model, entry.Items, full);
            }
        }
    }

    private static Radio Started(params (string Path, string? Value)[] changes) =>
        new TestRadio("DP4800e", "student-3.json", changes).Start();

    private static Radio StartedR7() => new TestRadio("R7 with keypad", "student-3.json").Start();

    private static (TestRadio Test, Radio Radio) Test()
    {
        var test = new TestRadio("DP4800e", "student-3.json");
        return (test, test.Start());
    }

    private static void Type(Radio radio, params RadioKey[] keys)
    {
        foreach (var key in keys)
        {
            radio.PressKey(key);
            radio.ReleaseKey(key);
        }
    }

    /// <summary>Goes from the home screen through the menu, marking each row and pressing Menu/OK.</summary>
    private static void Open(Radio radio, params object[] labels)
    {
        radio.OpenMenu();
        foreach (var label in labels)
        {
            var index = Labels(radio).ToList().IndexOf(label);
            Assert.True(index >= 0, $"{label} isn't in the menu.");
            var step = radio.Menu!.Title is null && radio.Model.Has(Shortcut.IconNumbers) ? Right : Down;
            for (var moves = 0; radio.Menu!.SelectedIndex != index && moves < 100; moves++)
            {
                Type(radio, step);
            }
            Type(radio, MenuOk);
        }
    }

    private static IEnumerable<object> Labels(Radio radio) => radio.Menu!.Rows.Select(row => row.Label);

    private static object Selected(Radio radio) => radio.Menu!.Rows[radio.Menu.SelectedIndex].Label;
}
