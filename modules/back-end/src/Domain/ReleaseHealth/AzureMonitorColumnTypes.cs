namespace Domain.ReleaseHealth;

/// <summary>
/// Column types of a Log Analytics query result. A binding's query must return one datetime column and one numeric
/// column.
/// </summary>
public class AzureMonitorColumnTypes
{
    public const string DateTime = "datetime";

    public const string Int = "int";

    public const string Long = "long";

    public const string Real = "real";

    public const string Decimal = "decimal";

    public static readonly string[] Numeric = { Int, Long, Real, Decimal };

    public static bool IsNumeric(string? type)
    {
        return Numeric.Contains(type);
    }
}
