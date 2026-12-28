using System.Globalization;
using RadioSimulator.Engine.Models;
using RadioSimulator.Ui.Radios;

namespace RadioSimulator.Ui.Tests;

public class ParameterTextsTests
{
    [Fact]
    public void Every_model_says_its_size_weight_and_protection()
    {
        Parameter[] expected = [Parameter.Dimensions, Parameter.Weight, Parameter.AudioPower, Parameter.OperatingTemperature, Parameter.Protection];

        Assert.All(RadioModels.All, model => Assert.Empty(expected.Except(model.Parameters.Select(item => item.Parameter))));
    }

    [Fact]
    public void Every_parameter_has_its_own_name()
    {
        var names = Enum.GetValues<Parameter>().Select(TestTexts.Localizer.Name).ToList();

        Assert.Equal(names.Distinct(), names);
    }

    [Fact]
    public void Values_have_units_and_the_numbers_of_the_language()
    {
        var before = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new("uk");
        try
        {
            var values = TestTexts.Localizer.ParametersOf(RadioModels.All.Single(model => model.Name == "R7a")).Select(item => item.Value).ToList();

            Assert.Contains("136–174 МГц, 1–5 Вт", values);
            Assert.Contains("131,8 × 56 × 31,3 мм", values);
            Assert.Contains("Ні", values);
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = before;
        }
    }

    [Fact]
    public void Every_value_of_every_model_can_be_said() =>
        Assert.All(RadioModels.All, model => Assert.All(TestTexts.Localizer.ParametersOf(model), item =>
            Assert.DoesNotContain("{", item.Value)));
}
