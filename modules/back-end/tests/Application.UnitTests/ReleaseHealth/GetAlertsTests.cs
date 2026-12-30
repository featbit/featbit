using Application.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class GetAlertsTests
{
    [Theory]
    [InlineData(null, null, 10, true)]
    [InlineData(0L, 253402300799999L, 100, true)]
    [InlineData(-1L, null, 10, false)]
    [InlineData(null, 253402300800000L, 10, false)]
    [InlineData(null, null, 101, false)]
    public void Validator_ChecksTheTimeRangeAndThePage(long? from, long? to, int pageSize, bool isValid)
    {
        var request = new GetAlerts { Filter = new AlertFilter { From = from, To = to, PageSize = pageSize } };

        Assert.Equal(isValid, new GetAlertsValidator().Validate(request).IsValid);
    }
}
