namespace Domain.ReleaseHealth;

public class PrometheusAuthenticationTypes
{
    public const string None = "none";

    public const string BearerToken = "bearer_token";

    public const string Basic = "basic";

    public static readonly string[] All = { None, BearerToken, Basic };

    public static bool IsDefined(string type)
    {
        return All.Contains(type);
    }
}