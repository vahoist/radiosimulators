using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Ui.Radios;

/// <summary>
/// What the radio says. It speaks the language of its own configuration, not the language of the interface,
/// so these words aren't in the interface texts.
/// </summary>
/// <remarks>On a real radio the words depend on the announcement files that are loaded into it. These are our own.</remarks>
public static class AnnouncementTexts
{
    public static string Say(this Announcement announcement, RadioConfiguration configuration, RadioLanguage language)
    {
        var zone = configuration.Zones.TakeWhile(zone => !ReferenceEquals(zone, announcement.Zone)).Count() + 1;
        var channel = announcement.ChannelPosition;
        var isProgrammed = announcement.Channel is not null;
        return language switch
        {
            RadioLanguage.En => $"Zone {zone}, channel {channel}{(isProgrammed ? "" : ", not programmed")}",
            RadioLanguage.Ru => $"Зона {zone}, канал {channel}{(isProgrammed ? "" : ", не запрограммирован")}",
            RadioLanguage.Uk => $"Зона {zone}, канал {channel}{(isProgrammed ? "" : ", не запрограмований")}",
            _ => throw new ArgumentOutOfRangeException(nameof(language)),
        };
    }

    public static string Code(this RadioLanguage language) => language switch
    {
        RadioLanguage.En => "en",
        RadioLanguage.Ru => "ru",
        RadioLanguage.Uk => "uk",
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };
}
