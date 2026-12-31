using System.Reflection;

namespace RadioSimulator.Engine;

/// <summary>Tells which build of the simulator is running. deploy.yml gives every build of the site its own number.</summary>
/// <param name="Version">For example <c>0.1.57</c>. A build on a developer's computer has <c>0.1.0-local</c>.</param>
/// <param name="Commit">The hash of the commit, or null for a local build.</param>
public sealed record BuildInfo(string Version, string? Commit)
{
    public static BuildInfo Current { get; } = Parse(
        typeof(BuildInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion);

    /// <param name="text">The version, and after a plus sign the commit.</param>
    public static BuildInfo Parse(string text) => text.Split('+', 2) is [var version, var commit] ? new(version, commit) : new(text, null);
}
