// Draft/reference schema for release health metric sources, metrics, bindings, flag metric mappings, metric monitors,
// metric snapshots and alerts, and the new permissions of the built-in Administrator policy.
// Not loaded by deployment initialization or integration fixtures.
// Promote into a versioned infra script after the schema is finalized.

db = db.getSiblingDB("featbit");

db.ReleaseHealthMetricSources.createIndex({ envId: 1 });
db.ReleaseHealthMetrics.createIndex({ projectId: 1, key: 1 }, { unique: true });
db.ReleaseHealthMetricSourceBindings.createIndex(
    { envId: 1, metricVersionId: 1, revision: -1 },
    { unique: true }
);
db.ReleaseHealthMetricSourceBindings.createIndex({ envId: 1, metricId: 1, createdAt: -1, _id: 1 });
db.ReleaseHealthFlagMetricMappings.createIndex({ envId: 1, flagId: 1, metricId: 1 }, { unique: true });
db.ReleaseHealthMetricMonitors.createIndex({ envId: 1, metricId: 1 }, { unique: true });
db.ReleaseHealthMetricSnapshots.createIndex({ bindingId: 1, queriedAt: -1 });
db.ReleaseHealthMetricSnapshots.createIndex({ queriedAt: 1 });
// a rule has at most one open alert
db.ReleaseHealthAlerts.createIndex({ ruleId: 1 }, { unique: true, partialFilterExpression: { recoveredAt: null } });
db.ReleaseHealthAlerts.createIndex({ envId: 1, flagId: 1, triggeredAt: -1 });

// add release health permissions to the built-in 'Administrator' policy
db.Policies.updateOne(
    { _id: UUID("3e961f0f-6fd4-4cf4-910f-52d356f8cc08") },
    {
        $addToSet: {
            "statements.$[project].actions": "ManageReleaseMetrics",
            "statements.$[env].actions": { $each: ["ManageReleaseMetricSources", "ManageReleaseMetricMonitors"] }
        }
    },
    {
        arrayFilters: [
            { "project.resourceType": "project" },
            { "env.resourceType": "env" }
        ]
    }
);
