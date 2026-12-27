using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Tests;

internal static class TestTexts
{
    public static IStringLocalizer<InterfaceTexts> Localizer { get; } = new ServiceCollection()
        .AddLocalization()
        .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
        .BuildServiceProvider()
        .GetRequiredService<IStringLocalizer<InterfaceTexts>>();
}
