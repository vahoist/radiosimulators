using Microsoft.Extensions.DependencyInjection;
using RadioSimulator.Ui.Localization;
using RadioSimulator.Ui.Radios;

namespace RadioSimulator.Ui;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRadioSimulatorUi(this IServiceCollection services) =>
        services
            .AddLocalization()
            .AddScoped<LanguagePreference>()
            .AddScoped<TonePlayer>()
            .AddScoped<AnnouncementPlayer>()
            .AddSingleton(TimeProvider.System);
}
