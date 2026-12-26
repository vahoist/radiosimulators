using System.Reflection;

namespace RadioSimulator.Engine;

/// <summary>Describes the radio engine that the screens run on.</summary>
public static class EngineInfo
{
    public static string Version { get; } =
        typeof(EngineInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion;
}
