using Domain.Resources;

namespace Domain.Policies;

public static class Permissions
{
    // Workspaces
    public const string UpdateWorkspaceGeneralSettings = nameof(UpdateWorkspaceGeneralSettings);
    public const string UpdateWorkspaceLicense = nameof(UpdateWorkspaceLicense);
    public const string UpdateWorkspaceSSOSettings = nameof(UpdateWorkspaceSSOSettings);

    // IAM
    public const string CanManageIAM = nameof(CanManageIAM);

    // Access tokens
    public const string ListAccessTokens = nameof(ListAccessTokens);
    public const string ManagePersonalAccessTokens = nameof(ManagePersonalAccessTokens);
    public const string ManageServiceAccessTokens = nameof(ManageServiceAccessTokens);

    // Relay proxies
    public const string ListRelayProxies = nameof(ListRelayProxies);
    public const string ManageRelayProxies = nameof(ManageRelayProxies);

    // Organizations
    public const string UpdateOrgName = nameof(UpdateOrgName);
    public const string UpdateOrgSortFlagsBy = nameof(UpdateOrgSortFlagsBy);
    public const string UpdateOrgDefaultUserPermissions = nameof(UpdateOrgDefaultUserPermissions);
    public const string CreateOrg = nameof(CreateOrg);

    // Projects
    public const string CanAccessProject = nameof(CanAccessProject);
    public const string CreateProject = nameof(CreateProject);
    public const string DeleteProject = nameof(DeleteProject);
    public const string UpdateProjectSettings = nameof(UpdateProjectSettings);
    public const string ManageReleaseMetrics = nameof(ManageReleaseMetrics);

    // Environments
    public const string CanAccessEnv = nameof(CanAccessEnv);
    public const string CreateEnv = nameof(CreateEnv);
    public const string DeleteEnv = nameof(DeleteEnv);
    public const string UpdateEnvSettings = nameof(UpdateEnvSettings);
    public const string DeleteEnvSecret = nameof(DeleteEnvSecret);
    public const string CreateEnvSecret = nameof(CreateEnvSecret);
    public const string UpdateEnvSecret = nameof(UpdateEnvSecret);
    public const string ViewEnvSecret = nameof(ViewEnvSecret);
    public const string ManageReleaseMetricSources = nameof(ManageReleaseMetricSources);
    public const string ManageReleaseMetricMonitors = nameof(ManageReleaseMetricMonitors);

    // Flags
    public const string CreateFlag = nameof(CreateFlag);
    public const string ArchiveFlag = nameof(ArchiveFlag);
    public const string RestoreFlag = nameof(RestoreFlag);
    public const string DeleteFlag = nameof(DeleteFlag);
    public const string CloneFlag = nameof(CloneFlag);
    public const string CopyFlagTo = nameof(CopyFlagTo);
    public const string ToggleFlag = nameof(ToggleFlag);
    public const string UpdateFlagName = nameof(UpdateFlagName);
    public const string UpdateFlagDescription = nameof(UpdateFlagDescription);
    public const string UpdateFlagOffVariation = nameof(UpdateFlagOffVariation);
    public const string UpdateFlagVariations = nameof(UpdateFlagVariations);
    public const string UpdateFlagTags = nameof(UpdateFlagTags);
    public const string UpdateFlagDefaultRule = nameof(UpdateFlagDefaultRule);
    public const string UpdateFlagIndividualTargeting = nameof(UpdateFlagIndividualTargeting);
    public const string UpdateFlagTargetingRules = nameof(UpdateFlagTargetingRules);
    public const string UpdateFlagReleaseMetrics = nameof(UpdateFlagReleaseMetrics);

    // Segments
    public const string CreateSegment = nameof(CreateSegment);
    public const string ArchiveSegment = nameof(ArchiveSegment);
    public const string RestoreSegment = nameof(RestoreSegment);
    public const string DeleteSegment = nameof(DeleteSegment);
    public const string UpdateSegmentName = nameof(UpdateSegmentName);
    public const string UpdateSegmentDescription = nameof(UpdateSegmentDescription);
    public const string UpdateSegmentTags = nameof(UpdateSegmentTags);
    public const string UpdateSegmentTargetingUsers = nameof(UpdateSegmentTargetingUsers);
    public const string UpdateSegmentRules = nameof(UpdateSegmentRules);

    public static readonly Dictionary<string, string> ResourceMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // Workspaces
        { UpdateWorkspaceGeneralSettings, ResourceTypes.Workspace },
        { UpdateWorkspaceLicense, ResourceTypes.Workspace },
        { UpdateWorkspaceSSOSettings, ResourceTypes.Workspace },

        // IAM
        { CanManageIAM, ResourceTypes.Iam },

        // Access tokens
        { ListAccessTokens, ResourceTypes.AccessToken },
        { ManagePersonalAccessTokens, ResourceTypes.AccessToken },
        { ManageServiceAccessTokens, ResourceTypes.AccessToken },

        // Relay proxies
        { ListRelayProxies, ResourceTypes.RelayProxy },
        { ManageRelayProxies, ResourceTypes.RelayProxy },

        // Organizations
        { UpdateOrgName, ResourceTypes.Organization },
        { UpdateOrgSortFlagsBy, ResourceTypes.Organization },
        { UpdateOrgDefaultUserPermissions, ResourceTypes.Organization },
        { CreateOrg, ResourceTypes.Organization },

        // Projects
        { CanAccessProject, ResourceTypes.Project },
        { CreateProject, ResourceTypes.Project },
        { DeleteProject, ResourceTypes.Project },
        { UpdateProjectSettings, ResourceTypes.Project },
        { ManageReleaseMetrics, ResourceTypes.Project },
        { CreateEnv, ResourceTypes.Project },

        // Environments
        { CanAccessEnv, ResourceTypes.Env },
        { DeleteEnv, ResourceTypes.Env },
        { UpdateEnvSettings, ResourceTypes.Env },
        { DeleteEnvSecret, ResourceTypes.Env },
        { CreateEnvSecret, ResourceTypes.Env },
        { UpdateEnvSecret, ResourceTypes.Env },
        { ViewEnvSecret, ResourceTypes.Env },
        { ManageReleaseMetricSources, ResourceTypes.Env },
        { ManageReleaseMetricMonitors, ResourceTypes.Env },

        // Flags
        { CreateFlag, ResourceTypes.FeatureFlag },
        { ArchiveFlag, ResourceTypes.FeatureFlag },
        { RestoreFlag, ResourceTypes.FeatureFlag },
        { DeleteFlag, ResourceTypes.FeatureFlag },
        { CloneFlag, ResourceTypes.FeatureFlag },
        { CopyFlagTo, ResourceTypes.FeatureFlag },
        { ToggleFlag, ResourceTypes.FeatureFlag },
        { UpdateFlagName, ResourceTypes.FeatureFlag },
        { UpdateFlagDescription, ResourceTypes.FeatureFlag },
        { UpdateFlagOffVariation, ResourceTypes.FeatureFlag },
        { UpdateFlagVariations, ResourceTypes.FeatureFlag },
        { UpdateFlagTags, ResourceTypes.FeatureFlag },
        { UpdateFlagDefaultRule, ResourceTypes.FeatureFlag },
        { UpdateFlagIndividualTargeting, ResourceTypes.FeatureFlag },
        { UpdateFlagTargetingRules, ResourceTypes.FeatureFlag },
        { UpdateFlagReleaseMetrics, ResourceTypes.FeatureFlag },

        // Segments
        { CreateSegment, ResourceTypes.Segment },
        { ArchiveSegment, ResourceTypes.Segment },
        { RestoreSegment, ResourceTypes.Segment },
        { DeleteSegment, ResourceTypes.Segment },
        { UpdateSegmentName, ResourceTypes.Segment },
        { UpdateSegmentDescription, ResourceTypes.Segment },
        { UpdateSegmentTags, ResourceTypes.Segment },
        { UpdateSegmentTargetingUsers, ResourceTypes.Segment },
        { UpdateSegmentRules, ResourceTypes.Segment }
    };

    public static readonly string[] All = ResourceMap.Keys.ToArray();

    public static bool IsDefined(string permission)
    {
        return ResourceMap.ContainsKey(permission);
    }
}
