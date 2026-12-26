namespace RadioSimulator.Engine.Tests;

public class EngineBoundaryTests
{
    [Fact]
    public void Engine_has_no_user_interface_dependencies()
    {
        string[] userInterfacePrefixes = ["Microsoft.AspNetCore", "Microsoft.JSInterop", "RadioSimulator.Ui"];

        var references = typeof(EngineInfo).Assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!);

        Assert.DoesNotContain(
            references,
            name => userInterfacePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));
    }
}
