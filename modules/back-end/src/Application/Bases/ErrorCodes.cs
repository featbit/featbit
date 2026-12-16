namespace Application.Bases;

public static class ErrorCodes
{
    // general
    public const string InternalServerError = nameof(InternalServerError);
    public const string Unauthorized = nameof(Unauthorized);
    public const string Forbidden = nameof(Forbidden);

    // application
    public const string ResourceNotFound = nameof(ResourceNotFound);
    public const string Conflict = nameof(Conflict);
    public const string NameHasBeenUsed = nameof(NameHasBeenUsed);
    public const string KeyHasBeenUsed = nameof(KeyHasBeenUsed);
    public const string BusinessRuleViolation = nameof(BusinessRuleViolation);

    // end user
    public const string EndUserLimitExceeded = nameof(EndUserLimitExceeded);

    // identity error codes
    public const string EmailPasswordMismatch = nameof(EmailPasswordMismatch);
    public const string ExternalUserCannotChangePassword = nameof(ExternalUserCannotChangePassword);
    public const string PasswordTooShort = nameof(PasswordTooShort);

    // policy
    public const string CannotModifySysManagedPolicy = nameof(CannotModifySysManagedPolicy);

    // end user
    public const string CannotModifyBuiltInProperty = nameof(CannotModifyBuiltInProperty);

    // segment
    public const string CannotDeleteUnArchivedSegment = nameof(CannotDeleteUnArchivedSegment);
    public const string SegmentIsBeingUsed = nameof(SegmentIsBeingUsed);

    // feature flag
    public const string CannotDeleteUnarchivedFeatureFlag = nameof(CannotDeleteUnarchivedFeatureFlag);

    // triggers
    public const string InvalidTriggerToken = nameof(InvalidTriggerToken);
    public const string TriggerTokenNotMatchOrHasExpired = nameof(TriggerTokenNotMatchOrHasExpired);

    // release health
    public const string CredentialKeyMissingOrInvalid = nameof(CredentialKeyMissingOrInvalid);
    public const string CredentialCannotBeDecrypted = nameof(CredentialCannotBeDecrypted);
    public const string ProviderNotSupported = nameof(ProviderNotSupported);
    public const string QueryPreviewFailed = nameof(QueryPreviewFailed);
    public const string MetricIsBeingUsed = nameof(MetricIsBeingUsed);
    public const string MetricSourceIsBeingUsed = nameof(MetricSourceIsBeingUsed);

    public static string Required(string parameterName) => $"{parameterName}_is_required";
    public static string Invalid(string parameterName) => $"{parameterName}_is_invalid";
}
