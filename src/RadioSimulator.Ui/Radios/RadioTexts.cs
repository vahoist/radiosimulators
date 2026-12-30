using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Ui.Radios;

/// <summary>Words of the display that no setting has.</summary>
public enum ScreenWord { Password, RadioLocked, Emergency, ChannelNumber, Unprogrammed, Monitor }

/// <summary>
/// The words on the radio's display. They follow the radio's own language, not the language of the interface.
/// </summary>
/// <remarks>
/// The words of the Motorola radios follow the R7 user guide, MN007848A01-AL, in English and Russian. Its Ukrainian words
/// aren't in the guide, so those are our own translation. The English words of the Hytera radios follow the HP78X and
/// HM78X user manuals R2.0. Their Russian and Ukrainian words are our own.
/// </remarks>
public static class RadioTexts
{
    private static readonly IReadOnlyDictionary<object, (string En, string Ru, string Uk)> Words =
        new Dictionary<object, (string, string, string)>
        {
            [MenuItem.Zone] = ("Zone", "Зона", "Зона"),
            [MenuItem.Contacts] = ("Contacts", "Контакты", "Контакти"),
            [MenuItem.Scan] = ("Scan", "Сканиров.", "Сканування"),
            [MenuItem.ScanState] = ("Scan State", "Сост. сканир.", "Стан сканув."),
            [MenuItem.Utilities] = ("Utilities", "Утилиты", "Утиліти"),
            [MenuItem.RadioSettings] = ("Radio Settings", "Параметры р/с", "Параметри р/с"),
            [MenuItem.Talkaround] = ("Talkaround", "Пр.связь", "Прям. зв’язок"),
            [MenuItem.TonesAlerts] = ("Tones/Alerts", "Тоны/опов", "Тони/сигнали"),
            [MenuItem.AllTones] = ("All Tones", "Все тоны", "Усі тони"),
            [MenuItem.TalkPermit] = ("Talk Permit", "Разр.разгов", "Дозвіл розм."),
            [MenuItem.KeypadTone] = ("Keypad Tone", "Тон клав", "Тон клавіш"),
            [MenuItem.PowerUpTone] = ("Power Up Tone", "Тон вкл.", "Тон увімк."),
            [MenuItem.Power] = ("Power", "Мощность", "Потужність"),
            [MenuItem.Display] = ("Display", "Дисплей", "Дисплей"),
            [MenuItem.MenuTimer] = ("Menu Timer", "Таймер меню", "Таймер меню"),
            [MenuItem.Squelch] = ("Squelch", "ШПД", "Шумозаглуш."),
            [MenuItem.KeypadLock] = ("Keypad Lock", "Блокир.клав.", "Блок. клав."),
            [MenuItem.Languages] = ("Languages", "Языки", "Мови"),
            [MenuItem.LedIndicator] = ("LED Indicator", "LED", "Світлодіод"),
            [MenuItem.VoiceAnnouncement] = ("Voice Announce", "Голос.объявл.", "Голос. оголош."),
            [MenuItem.RadioInfo] = ("Radio Info", "Инф.о р/с", "Інфо про р/с"),
            [MenuItem.BatteryInfo] = ("Battery Info", "Инф. об аккум.", "Акумулятор"),
            [MenuItem.MyId] = ("My ID", "Мой ИД", "Мій ID"),
            [MenuOption.Enabled] = ("Enabled", "Активировано", "Увімкнено"),
            [MenuOption.TurnOn] = ("Turn On", "Вкл.", "Увімкнути"),
            [MenuOption.TurnOff] = ("Turn Off", "Выкл.", "Вимкнути"),
            [MenuItem.Settings] = ("Settings", "Настройки", "Налаштування"),
            [MenuItem.BasicSettings] = ("Basic Settings", "Основные", "Основні"),
            [MenuItem.CallSettings] = ("Call Settings", "Вызовы", "Виклики"),
            [MenuItem.DeviceInformation] = ("Device Information", "Об устройстве", "Про пристрій"),
            [MenuItem.NightMode] = ("Night Mode", "Ночной режим", "Нічний режим"),
            [MenuItem.Messages] = ("Message", "Сообщения", "Повідомлення"),
            [MenuItem.NewMessage] = ("Msg New", "Новое сообщ.", "Нове повід."),
            [MenuItem.Conversations] = ("Msg", "Переписка", "Листування"),
            [MenuItem.CallLog] = ("Call Logs", "Журнал вызовов", "Журнал викликів"),
            [MenuOption.Send] = ("Send", "Отправить", "Надіслати"),
            [MenuOption.Reply] = ("Reply", "Ответить", "Відповісти"),
            [MenuOption.Delete] = ("Delete", "Удалить", "Видалити"),
            [MenuOption.DeleteAll] = ("Delete All", "Удалить все", "Видалити всі"),
            [MenuOption.Empty] = ("Empty", "Пусто", "Порожньо"),
            [MenuOption.Notifications] = ("Notifications", "Уведомления", "Сповіщення"),
            [NotificationKind.MissedCall] = ("Missed Call", "Пропущ. вызов", "Пропущ. виклик"),
            [NotificationKind.Emergency] = ("Emergency", "Авария", "Аварія"),
            [CallDirection.Dialed] = ("Dialed", "Исходящий", "Вихідний"),
            [CallDirection.Received] = ("Received", "Принятый", "Прийнятий"),
            [CallDirection.Missed] = ("Missed", "Пропущенный", "Пропущений"),
            [MenuOption.SetDefault] = ("Set Default", "По умолчанию", "За замовчуванням"),
            [MenuOption.NeverCloses] = ("Infinite", "Без огранич.", "Без обмежень"),
            [PowerLevel.High] = ("High", "Большая", "Висока"),
            [PowerLevel.Low] = ("Low", "Малая", "Низька"),
            [Squelch.Normal] = ("Normal", "Норм.", "Звичайний"),
            [Squelch.Tight] = ("Tight", "Высок. ШПД", "Посилений"),
            [CallType.Group] = ("Group Call", "Группов. вызов", "Груп. виклик"),
            [CallType.Private] = ("Private Call", "Частный вызов", "Приват. виклик"),
            [CallType.All] = ("All Call", "Общий вызов", "Загал. виклик"),
            [BatteryLevel.High] = ("High", "Высокий", "Високий"),
            [BatteryLevel.Fair] = ("Medium", "Средний", "Середній"),
            [BatteryLevel.Low] = ("Low", "Низкий", "Низький"),
            // Each language has its own name in every list.
            [RadioLanguage.En] = ("English", "English", "English"),
            [RadioLanguage.Ru] = ("Русский", "Русский", "Русский"),
            [RadioLanguage.Uk] = ("Українська", "Українська", "Українська"),
            [ScreenWord.Password] = ("Password", "Пароль", "Пароль"),
            [ScreenWord.RadioLocked] = ("Radio Locked", "Радиостанц. заблок.", "Р/с заблоковано"),
            [ScreenWord.Emergency] = ("Emergency", "Авария", "Аварія"),
            [ScreenWord.ChannelNumber] = ("Channel", "Канал", "Канал"),
            [ScreenWord.Unprogrammed] = ("Unprogrammed", "Не запрогр.", "Не запрогр."),
            [ScreenWord.Monitor] = ("Monitor", "Монитор", "Монітор"),
        };

    /// <summary>What the Hytera radios call differently.</summary>
    private static readonly IReadOnlyDictionary<object, (string En, string Ru, string Uk)> HyteraWords =
        new Dictionary<object, (string, string, string)>
        {
            [MenuItem.Contacts] = ("Contact", "Контакты", "Контакти"),
            [MenuItem.ScanState] = ("Scan On/Off", "Вкл./выкл.", "Увімк./вимк."),
            [MenuItem.Talkaround] = ("Talk Around", "Прямая связь", "Прямий зв’язок"),
            [MenuItem.Power] = ("Power Level", "Мощность", "Потужність"),
            [MenuItem.Languages] = ("Language", "Язык", "Мова"),
            [MenuItem.BatteryInfo] = ("Device Status", "Состояние", "Стан"),
            [MenuItem.MyId] = ("Radio Information", "Радиостанция", "Радіостанція"),
            [PowerLevel.High] = ("High Power", "Высокая", "Висока"),
            [PowerLevel.Low] = ("Low Power", "Низкая", "Низька"),
            [MenuItem.Squelch] = ("Squelch", "Шумоподавл.", "Шумозаглуш."),
            [Squelch.Tight] = ("Tight", "Усиленный", "Посилений"),
            [ScreenWord.RadioLocked] = ("Locked. Contact your dealer", "Заблокировано. Обратитесь к дилеру", "Заблоковано. Зверніться до дилера"),
        };

    /// <summary>A word on the display of a radio, in its language.</summary>
    public static string Word(this Radio radio, object label) => Name(label, radio.Language, radio.Model);

    /// <param name="label">An enum value of the menu, a time, or a text from the configuration, which stays as it is.</param>
    public static string Name(object label, RadioLanguage language, RadioModel? model = null) => label switch
    {
        string text => text,
        TimeSpan time => $"{time.TotalSeconds} {In(language, ("s", "с", "с"))}",
        _ when model is { Maker: Maker.Hytera } && HyteraWords.TryGetValue(label, out var words) => In(language, words),
        _ => In(language, Words[label]),
    };

    /// <summary>The R7 and the DM4600e show what their front buttons do. A button without a function has no name.</summary>
    public static string ShortName(ButtonFunction function, RadioLanguage language) => function switch
    {
        ButtonFunction.Unassigned => "",
        ButtonFunction.AllAlertTones => Name(MenuItem.AllTones, language),
        ButtonFunction.BatteryIndicator => Name(MenuItem.BatteryInfo, language),
        ButtonFunction.ChannelAnnouncement or ButtonFunction.VoiceAnnouncement => Name(MenuItem.VoiceAnnouncement, language),
        ButtonFunction.ChannelUp or ButtonFunction.ChannelDown => Name(ScreenWord.ChannelNumber, language),
        ButtonFunction.Contacts => Name(MenuItem.Contacts, language),
        ButtonFunction.EmergencyOn or ButtonFunction.EmergencyOff => Name(ScreenWord.Emergency, language),
        ButtonFunction.HighLowPower => Name(MenuItem.Power, language),
        ButtonFunction.KeypadLock => Name(MenuItem.KeypadLock, language),
        ButtonFunction.Monitor => Name(ScreenWord.Monitor, language),
        ButtonFunction.RepeaterTalkaround => Name(MenuItem.Talkaround, language),
        ButtonFunction.Scan => Name(MenuItem.Scan, language),
        ButtonFunction.TightNormalSquelch => Name(MenuItem.Squelch, language),
        ButtonFunction.ZoneSelection or ButtonFunction.ZoneToggle or ButtonFunction.ZoneUp or ButtonFunction.ZoneDown => Name(MenuItem.Zone, language),
        _ => throw new ArgumentOutOfRangeException(nameof(function)),
    };

    public static string Message(Notice notice, RadioLanguage language) => In(language, notice.Kind switch
    {
        NoticeKind.ZoneSelected => ($"{notice.Name} Selected", $"Выбрана {notice.Name}", $"Вибрано {notice.Name}"),
        NoticeKind.ScanOn => ("Scan On", "Скан. вкл.", "Скан. увімк."),
        NoticeKind.ScanOff => ("Scan Off", "Скан. выкл.", "Скан. вимк."),
        NoticeKind.WrongPassword => ("Wrong Password", "Неверный пароль", "Неправильний пароль"),
        NoticeKind.MessageSent => ("Message Sent", "Сообщение отправлено", "Повідомлення надіслано"),
        NoticeKind.MessageNotSent => ("Send Failed", "Не отправлено", "Не надіслано"),
        NoticeKind.NewMessage => ("New Message", "Новое сообщение", "Нове повідомлення"),
        NoticeKind.CallEnded => ("Call Ended", "Вызов завершен", "Виклик завершено"),
        NoticeKind.KeypadLocked => ("Locked: Menu, *", "Блок.: Меню, *", "Блок.: Меню, *"),
        _ => throw new ArgumentOutOfRangeException(nameof(notice)),
    });

    private static string In(RadioLanguage language, (string En, string Ru, string Uk) words) => language switch
    {
        RadioLanguage.En => words.En,
        RadioLanguage.Ru => words.Ru,
        RadioLanguage.Uk => words.Uk,
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };
}
