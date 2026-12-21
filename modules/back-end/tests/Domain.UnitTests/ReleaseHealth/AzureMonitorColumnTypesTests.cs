using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class AzureMonitorColumnTypesTests
{
    [Theory]
    [InlineData("int", true)]
    [InlineData("long", true)]
    [InlineData("real", true)]
    [InlineData("decimal", true)]
    [InlineData("datetime", false)]
    [InlineData("string", false)]
    [InlineData("bool", false)]
    [InlineData("dynamic", false)]
    [InlineData(null, false)]
    public void IsNumeric(string? type, bool expected)
    {
        Assert.Equal(expected, AzureMonitorColumnTypes.IsNumeric(type));
    }
}
