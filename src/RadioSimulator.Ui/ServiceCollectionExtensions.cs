using Microsoft.Extensions.DependencyInjection;
using RadioSimulator.Ui.Localization;

namespace RadioSimulator.Ui;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRadioSimulatorUi(this IServiceCollection services) =>
        services
            .AddLocalization()
            .AddScoped<LanguagePreference>();
}
