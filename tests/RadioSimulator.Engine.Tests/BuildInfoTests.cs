namespace RadioSimulator.Engine.Tests;

public class BuildInfoTests
{
    [Fact]
    public void A_build_of_the_site_has_a_number_and_a_commit() =>
        Assert.Equal(new BuildInfo("0.1.57", "036044e"), BuildInfo.Parse("0.1.57+036044e"));

    [Fact]
    public void A_local_build_has_no_commit() =>
        Assert.Equal(new BuildInfo("0.1.0-local", null), BuildInfo.Parse("0.1.0-local"));
}
