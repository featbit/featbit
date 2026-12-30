-- Draft/reference schema for release health metric sources, metrics, bindings, flag metric mappings, metric monitors,
-- metric snapshots and alerts, and the new permissions of the built-in Administrator policy.
-- Not loaded by deployment initialization or integration fixtures.
-- Promote into a versioned infra script after the schema is finalized.

\connect featbit

CREATE TABLE IF NOT EXISTS release_health_metric_sources
(
    id             uuid PRIMARY KEY,
    env_id         uuid                     NOT NULL,
    name           varchar(256)             NOT NULL,
    provider_type  varchar(64)              NOT NULL,
    settings       jsonb                    NOT NULL,
    credential     text,
    created_at     timestamp with time zone NOT NULL,
    updated_at     timestamp with time zone NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_release_health_metric_sources_env_id
    ON release_health_metric_sources (env_id);

CREATE TABLE IF NOT EXISTS release_health_metrics
(
    id                 uuid PRIMARY KEY,
    project_id         uuid                      NOT NULL,
    key                varchar(128)              NOT NULL,
    name               varchar(256)              NOT NULL,
    description        varchar(1024),
    category           varchar(32),
    fraction_digits    integer                   NOT NULL,
    current_version_id uuid                      NOT NULL,
    versions           jsonb                     NOT NULL,
    created_at         timestamp with time zone  NOT NULL,
    updated_at         timestamp with time zone  NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_release_health_metrics_project_id_key
    ON release_health_metrics (project_id, key);

CREATE TABLE IF NOT EXISTS release_health_metric_source_bindings
(
    id                  uuid                     PRIMARY KEY,
    env_id              uuid                     NOT NULL,
    metric_id           uuid                     NOT NULL,
    metric_version_id   uuid                     NOT NULL,
    metric_source_id    uuid                     NOT NULL,
    query_configuration jsonb                    NOT NULL,
    created_at          timestamp with time zone NOT NULL,
    revision            integer                  NOT NULL,
    query_status        varchar(32)              NOT NULL,
    last_queried_at     timestamp with time zone
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_release_health_metric_source_bindings_revision
    ON release_health_metric_source_bindings (env_id, metric_version_id, revision DESC);

CREATE INDEX IF NOT EXISTS ix_release_health_metric_source_bindings_history
    ON release_health_metric_source_bindings (env_id, metric_id, created_at DESC, id);

CREATE TABLE IF NOT EXISTS release_health_flag_metric_mappings
(
    id           uuid                     PRIMARY KEY,
    env_id       uuid                     NOT NULL,
    flag_id      uuid                     NOT NULL,
    metric_id    uuid                     NOT NULL,
    rules        jsonb                    NOT NULL,
    rule_results jsonb                    NOT NULL,
    queried_at   timestamp with time zone,
    created_at   timestamp with time zone NOT NULL,
    updated_at   timestamp with time zone NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_release_health_flag_metric_mappings_flag_metric
    ON release_health_flag_metric_mappings (env_id, flag_id, metric_id);

CREATE TABLE IF NOT EXISTS release_health_metric_monitors
(
    id         uuid                     PRIMARY KEY,
    env_id     uuid                     NOT NULL,
    metric_id  uuid                     NOT NULL,
    is_paused  boolean                  NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_release_health_metric_monitors_metric
    ON release_health_metric_monitors (env_id, metric_id);

CREATE TABLE IF NOT EXISTS release_health_metric_snapshots
(
    id             uuid                     PRIMARY KEY,
    binding_id     uuid                     NOT NULL,
    queried_at     timestamp with time zone NOT NULL,
    completed_at   timestamp with time zone NOT NULL,
    status         varchar(32)              NOT NULL,
    failure_reason varchar(64),
    points         jsonb                    NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_release_health_metric_snapshots_binding
    ON release_health_metric_snapshots (binding_id, queried_at DESC);

CREATE INDEX IF NOT EXISTS ix_release_health_metric_snapshots_queried_at
    ON release_health_metric_snapshots (queried_at);

CREATE TABLE IF NOT EXISTS release_health_alerts
(
    id           uuid                     PRIMARY KEY,
    env_id       uuid                     NOT NULL,
    flag_id      uuid                     NOT NULL,
    metric_id    uuid                     NOT NULL,
    rule_id      uuid                     NOT NULL,
    triggered_at timestamp with time zone NOT NULL,
    recovered_at timestamp with time zone,
    trigger      jsonb                    NOT NULL,
    recovery     jsonb
);

-- a rule has at most one open alert
CREATE UNIQUE INDEX IF NOT EXISTS ix_release_health_alerts_open
    ON release_health_alerts (rule_id) WHERE recovered_at IS NULL;

CREATE INDEX IF NOT EXISTS ix_release_health_alerts_flag
    ON release_health_alerts (env_id, flag_id, triggered_at DESC);

-- add release health permissions to the built-in 'Administrator' policy
UPDATE policies
SET statements = (
    SELECT jsonb_agg(
        CASE stmt ->> 'resourceType'
            WHEN 'project' THEN
                jsonb_set(stmt, '{actions}', stmt -> 'actions' || '["ManageReleaseMetrics"]'::jsonb)
            WHEN 'env' THEN
                jsonb_set(stmt, '{actions}', stmt -> 'actions' ||
                    '["ManageReleaseMetricSources", "ManageReleaseMetricMonitors"]'::jsonb)
            ELSE stmt
        END
        ORDER BY position
    )
    FROM jsonb_array_elements(statements) WITH ORDINALITY AS statement(stmt, position)
)
WHERE id = '3e961f0f-6fd4-4cf4-910f-52d356f8cc08'
  AND NOT statements @> '[{"actions": ["ManageReleaseMetrics"]}]';
