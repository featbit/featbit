// Draft/reference schema for release metric source connections.
// Not loaded by deployment initialization or integration fixtures.
// Promote into a versioned infra script after the schema is finalized.

db = db.getSiblingDB("featbit");

db.ReleaseMetricSourceConnections.createIndex(
    { envId: 1 },
    { partialFilterExpression: { isDeleted: false } }
);
