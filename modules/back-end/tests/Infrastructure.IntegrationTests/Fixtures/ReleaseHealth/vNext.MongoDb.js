// Draft/reference schema for release health metric sources and metrics.
// Not loaded by deployment initialization or integration fixtures.
// Promote into a versioned infra script after the schema is finalized.

db = db.getSiblingDB("featbit");

db.ReleaseHealthMetricSources.createIndex({ envId: 1 });
db.ReleaseHealthMetrics.createIndex({ projectId: 1, key: 1 }, { unique: true });
db.ReleaseHealthMetricVersions.createIndex({ metricId: 1, version: 1 }, { unique: true });
