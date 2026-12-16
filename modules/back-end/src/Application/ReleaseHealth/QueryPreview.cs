namespace Application.ReleaseHealth;

/// <summary>
/// The result of running a source binding's query once over a recent time range.
/// </summary>
public class QueryPreview
{
    public bool Success { get; set; }

    /// <summary>
    /// Why the preview failed, one of <see cref="QueryPreviewReasons"/>. Null when it succeeded.
    /// </summary>
    public string Reason { get; set; }

    /// <summary>
    /// The provider's own message for a query it can't parse, so the query can be fixed. Null for any other result.
    /// </summary>
    public string Error { get; set; }

    /// <summary>
    /// The number of series the query returned. A binding needs exactly one, or none when there is no data yet.
    /// </summary>
    public int SeriesCount { get; set; }

    public DateTime Start { get; set; }

    public DateTime End { get; set; }

    public string Step { get; set; }

    /// <summary>
    /// The points of the series, oldest first. Empty when the query returned no data or a value isn't a number.
    /// </summary>
    public List<MetricPoint> Points { get; set; } = [];

    public QueryPreview Fail(string reason, string error = null)
    {
        Success = false;
        Reason = reason;
        Error = error;
        return this;
    }
}

public record MetricPoint(DateTime Timestamp, double Value);

/// <summary>
/// The only details a failed preview returns. Provider errors are never passed on, except the message about a query
/// that can't be parsed, which only describes the user's own query.
/// </summary>
public static class QueryPreviewReasons
{
    public const string CredentialMissing = ConnectionTestReasons.CredentialMissing;

    public const string EndpointNotAllowed = ConnectionTestReasons.EndpointNotAllowed;

    public const string AuthenticationFailed = ConnectionTestReasons.AuthenticationFailed;

    public const string AccessDenied = ConnectionTestReasons.AccessDenied;

    public const string Timeout = ConnectionTestReasons.Timeout;

    public const string Unreachable = ConnectionTestReasons.Unreachable;

    public const string UnexpectedResponse = ConnectionTestReasons.UnexpectedResponse;

    /// <summary>
    /// The provider can't parse the query. <see cref="QueryPreview.Error"/> says why.
    /// </summary>
    public const string QueryInvalid = nameof(QueryInvalid);

    /// <summary>
    /// The provider parsed the query but couldn't run it, e.g. because it reads too much data.
    /// </summary>
    public const string QueryFailed = nameof(QueryFailed);

    public const string MultipleSeries = nameof(MultipleSeries);

    /// <summary>
    /// A point isn't a finite number, or its time is missing or out of order.
    /// </summary>
    public const string InvalidPoint = nameof(InvalidPoint);

    /// <summary>
    /// A value is outside the unit's own range or the metric version's minimum and maximum.
    /// </summary>
    public const string ValueOutOfRange = nameof(ValueOutOfRange);
}
