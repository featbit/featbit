namespace Application.Bases.Exceptions;

public class FeatureNotImplementedException : Exception
{
    public FeatureNotImplementedException() : base("This feature is not implemented yet.")
    {
    }
}
