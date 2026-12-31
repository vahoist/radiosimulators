using Microsoft.Extensions.DependencyInjection;
using RadioSimulator.Ui.Files;
using RadioSimulator.Ui.Labs;
using RadioSimulator.Ui.Localization;
using RadioSimulator.Ui.Programming;
using RadioSimulator.Ui.Radios;

namespace RadioSimulator.Ui;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRadioSimulatorUi(this IServiceCollection services) =>
        services
            .AddLocalization()
            .AddScoped<LanguagePreference>()
            .AddScoped<TonePlayer>()
            .AddScoped<ButtonNumbers>()
            .AddScoped<FileStore>()
            .AddScoped<ExerciseLibrary>()
            .AddScoped<LabSession>()
            .AddScoped<ProgrammingSession>()
            .AddScoped<AnnouncementPlayer>()
            .AddSingleton(TimeProvider.System);
}
