using System.Net;
using System.Text;
using Application.ReleaseHealth;
using Infrastructure.Services.ReleaseHealth;

namespace Infrastructure.UnitTests.Services.ReleaseHealth;

/// <summary>
/// Reads Prometheus query_range responses in the documented format. The requests themselves are checked by hand
/// against a real Prometheus.
/// </summary>
public class PrometheusPreviewerTests
{
    private static QueryPreview Read(string json) =>
        PrometheusPreviewer.ReadPoints(new QueryPreview(), Encoding.UTF8.GetBytes(json));

    private static QueryPreview ReadError(HttpStatusCode statusCode, string body) =>
        PrometheusPreviewer.ReadError(new QueryPreview(), statusCode, Encoding.UTF8.GetBytes(body));

    private static string Matrix(params string[] series) =>
        """{"status":"success","data":{"resultType":"matrix","result":[""" + string.Join(",", series) + "]}}";

    [Fact]
    public void OneSeries_ReturnsItsPoints()
    {
        var preview = Read(Matrix("""{"metric":{},"values":[[1700000000,"2.5"],[1700000060.5,"1e-3"]]}"""));

        Assert.True(preview.Success);
        Assert.Equal(1, preview.SeriesCount);
        Assert.Equal([2.5, 0.001], preview.Points.Select(x => x.Value));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000).UtcDateTime, preview.Points[0].Timestamp);
    }

    [Fact]
    public void NoSeries_SucceedsWithoutPoints()
    {
        var preview = Read(Matrix());

        Assert.True(preview.Success);
        Assert.Equal(0, preview.SeriesCount);
        Assert.Empty(preview.Points);
    }

    [Fact]
    public void TwoSeries_Fail()
    {
        var preview = Read(Matrix(
            """{"metric":{"pod":"a"},"values":[[1700000000,"1"]]}""",
            """{"metric":{"pod":"b"},"values":[[1700000000,"2"]]}"""));

        Assert.False(preview.Success);
        Assert.Equal(QueryPreviewReasons.MultipleSeries, preview.Reason);
        Assert.Equal(2, preview.SeriesCount);
    }

    [Theory]
    [InlineData("""[[1700000000,"NaN"]]""")]
    [InlineData("""[[1700000000,"+Inf"]]""")]
    [InlineData("""[[1700000000,"-Inf"]]""")]
    [InlineData("""[[1700000000,"abc"]]""")]
    [InlineData("""[[1700000000,1]]""")]
    [InlineData("""[[1700000060,"1"],[1700000000,"2"]]""")]
    public void AValueThatIsNotAFiniteNumberInTimeOrder_Fails(string values)
    {
        var preview = Read(Matrix($$"""{"metric":{},"values":{{values}}}"""));

        Assert.False(preview.Success);
        Assert.Equal(QueryPreviewReasons.InvalidPoint, preview.Reason);
        Assert.Empty(preview.Points);
    }

    [Fact]
    public void ANativeHistogram_Fails()
    {
        var preview = Read(Matrix("""{"metric":{},"histograms":[[1700000000,{"count":"1","sum":"1"}]]}"""));

        Assert.Equal(QueryPreviewReasons.InvalidPoint, preview.Reason);
    }

    [Fact]
    public void AnInstantVector_IsUnexpected()
    {
        var preview = Read("""{"status":"success","data":{"resultType":"vector","result":[]}}""");

        Assert.Equal(QueryPreviewReasons.UnexpectedResponse, preview.Reason);
    }

    [Fact]
    public void AParseError_PassesOnTheMessage_Truncated()
    {
        var message = "invalid parameter \\\"query\\\": 1:5: parse error: unexpected" + new string('x', 600);

        var preview = ReadError(HttpStatusCode.BadRequest,
            $$"""{"status":"error","errorType":"bad_data","error":"{{message}}"}""");

        Assert.Equal(QueryPreviewReasons.QueryInvalid, preview.Reason);
        Assert.StartsWith("invalid parameter \"query\": 1:5: parse error", preview.Error);
        Assert.Equal(500, preview.Error.Length);
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"status":"error","errorType":"execution","error":"secret"}""", QueryPreviewReasons.QueryFailed)]
    [InlineData(HttpStatusCode.ServiceUnavailable, """{"status":"error","errorType":"timeout","error":"secret"}""", QueryPreviewReasons.Timeout)]
    [InlineData(HttpStatusCode.Unauthorized, "secret", QueryPreviewReasons.AuthenticationFailed)]
    [InlineData(HttpStatusCode.Forbidden, "secret", QueryPreviewReasons.AccessDenied)]
    [InlineData(HttpStatusCode.BadGateway, "<html>secret</html>", QueryPreviewReasons.UnexpectedResponse)]
    // only a 400 from the Prometheus API itself is the user's query
    [InlineData(HttpStatusCode.InternalServerError, """{"status":"error","errorType":"bad_data","error":"secret"}""", QueryPreviewReasons.UnexpectedResponse)]
    public void OtherErrors_ReturnOnlyAReason(HttpStatusCode statusCode, string body, string reason)
    {
        var preview = ReadError(statusCode, body);

        Assert.Equal(reason, preview.Reason);
        Assert.Null(preview.Error);
    }
}
