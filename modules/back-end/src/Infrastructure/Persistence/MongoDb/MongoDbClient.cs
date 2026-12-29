using Domain.AccessTokens;
using Domain.Workspaces;
using Domain.AuditLogs;
using Domain.EndUsers;
using Domain.FeatureFlags;
using Domain.FlagChangeRequests;
using Domain.FlagDrafts;
using Domain.FlagRevisions;
using Domain.FlagSchedules;
using Domain.Groups;
using Domain.Members;
using Domain.Mcp;
using Domain.Organizations;
using Domain.ReleaseHealth;
using Domain.Policies;
using Domain.Projects;
using Domain.RefreshTokens;
using Domain.RelayProxies;
using Domain.Experiments;
using Domain.Segments;
using Domain.Triggers;
using Domain.Users;
using Domain.Webhooks;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Environment = Domain.Environments.Environment;

namespace Infrastructure.Persistence.MongoDb;

public class MongoDbClient
{
    protected MongoClient MongoClient { get; }

    public IMongoDatabase Database { get; }

    public MongoDbClient(IOptions<MongoDbOptions> options)
    {
        var value = options.Value;

        MongoClient = new MongoClient(value.ConnectionString);
        Database = MongoClient.GetDatabase(value.Database);
    }

    private readonly Dictionary<Type, string> _collectionNameMap = new()
    {
        { typeof(User), "Users" },
        { typeof(RefreshToken), "RefreshTokens" },

        { typeof(Workspace), "Workspaces" },

        { typeof(WorkspaceUser), "WorkspaceUsers" },

        { typeof(Organization), "Organizations" },
        { typeof(OrganizationUser), "OrganizationUsers" },
        { typeof(Project), "Projects" },
        { typeof(Environment), "Environments" },
        { typeof(EndUser), "EndUsers" },
        { typeof(GlobalUser), "EndUsers" },
        { typeof(EndUserProperty), "EndUserProperties" },
        { typeof(Segment), "Segments" },
        { typeof(FeatureFlag), "FeatureFlags" },
        { typeof(FlagRevision), "FlagRevisions" },
        { typeof(FlagDraft), "FlagDrafts" },
        { typeof(FlagSchedule), "FlagSchedules" },
        { typeof(FlagChangeRequest), "FlagChangeRequests" },
        { typeof(Trigger), "Triggers" },
        { typeof(AuditLog), "AuditLogs" },

        { typeof(Group), "Groups" },
        { typeof(Policy), "Policies" },
        { typeof(GroupMember), "GroupMembers" },
        { typeof(GroupPolicy), "GroupPolicies" },
        { typeof(MemberPolicy), "MemberPolicies" },

        { typeof(Experiment), "Experiments" },
        { typeof(ExperimentRun), "ExperimentRuns" },
        { typeof(ExperimentLayer), "ExperimentLayers" },
        { typeof(ExperimentMetric), "ExperimentMetrics" },
        { typeof(ExperimentExposureEvent), "ExperimentExposureEvents" },
        { typeof(ExperimentMetricEvent), "ExperimentMetricEvents" },
        { typeof(ExperimentRunAssignment), "ExperimentRunAssignments" },

        { typeof(AccessToken), "AccessTokens" },
        { typeof(McpDeviceAuthorization), "McpDeviceAuthorizations" },
        { typeof(McpRefreshAuthorization), "McpRefreshAuthorizations" },
        { typeof(McpAccessTokenSession), "McpAccessTokenSessions" },
        { typeof(RelayProxy), "RelayProxies" },
        { typeof(Webhook), "Webhooks" },
        { typeof(WebhookDelivery), "WebhookDeliveries" },

        { typeof(MetricSource), "ReleaseHealthMetricSources" },
        { typeof(Metric), "ReleaseHealthMetrics" },
        { typeof(MetricSourceBinding), "ReleaseHealthMetricSourceBindings" },
        { typeof(FlagMetricMapping), "ReleaseHealthFlagMetricMappings" },
        { typeof(MetricMonitor), "ReleaseHealthMetricMonitors" },
        { typeof(MetricSnapshot), "ReleaseHealthMetricSnapshots" },
        { typeof(Alert), "ReleaseHealthAlerts" }
    };

    public IMongoCollection<TEntity> CollectionOf<TEntity>()
    {
        var collectionName = CollectionNameOf<TEntity>();
        var collection = Database.GetCollection<TEntity>(collectionName);
        return collection;
    }

    public IMongoCollection<BsonDocument> CollectionOf(string collectionName)
    {
        return Database.GetCollection<BsonDocument>(collectionName);
    }

    public string CollectionNameOf<TEntity>()
    {
        if (!_collectionNameMap.TryGetValue(typeof(TEntity), out var collectionName))
        {
            var exception = new ArgumentException(
                $"collection name of type {typeof(TEntity)} is not registered, " +
                "please register in _collectionNameMap first.");

            throw exception;
        }

        return collectionName;
    }

    public IQueryable<TEntity> QueryableOf<TEntity>()
    {
        return CollectionOf<TEntity>().AsQueryable();
    }
}
