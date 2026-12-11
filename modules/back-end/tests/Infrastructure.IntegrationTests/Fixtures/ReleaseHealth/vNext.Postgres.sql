-- Draft/reference schema for release health metric sources.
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
    credential     jsonb,
    created_at     timestamp with time zone NOT NULL,
    updated_at     timestamp with time zone NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_release_health_metric_sources_env_id
    ON release_health_metric_sources (env_id);
