// Draft/reference schema for release health metric sources.
// Not loaded by deployment initialization or integration fixtures.
// Promote into a versioned infra script after the schema is finalized.

db = db.getSiblingDB("featbit");

db.ReleaseHealthMetricSources.createIndex({ envId: 1 });
