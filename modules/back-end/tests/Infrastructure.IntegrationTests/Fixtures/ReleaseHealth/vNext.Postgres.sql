-- Draft/reference schema for release health metric sources and metrics.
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
    id              uuid PRIMARY KEY,
    project_id      uuid                     NOT NULL,
    key             varchar(128)             NOT NULL,
    name            varchar(256)             NOT NULL,
    description     varchar(1024),
    category        varchar(32),
    fraction_digits integer                  NOT NULL,
    created_at      timestamp with time zone NOT NULL,
    updated_at      timestamp with time zone NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_release_health_metrics_project_id_key
    ON release_health_metrics (project_id, key);

CREATE TABLE IF NOT EXISTS release_health_metric_versions
(
    id               uuid PRIMARY KEY,
    metric_id        uuid                     NOT NULL,
    version          integer                  NOT NULL,
    result_semantics varchar(1024)            NOT NULL,
    result_contract  jsonb                    NOT NULL,
    created_at       timestamp with time zone NOT NULL,
    creator_id       uuid                     NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_release_health_metric_versions_metric_id_version
    ON release_health_metric_versions (metric_id, version);
