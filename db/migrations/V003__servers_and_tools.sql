-- Historia 1.1: servidores MCP y sus herramientas. Las escribe solo la gateway (AD-3).
-- Intercalación ICU no determinista: «Gestor», «gestor» y «géstor» son el mismo nombre.
CREATE COLLATION ci_ai (provider = icu, locale = 'und-u-ks-level1', deterministic = false);

CREATE TABLE servers (
  id                   uuid        NOT NULL,
  name                 text        COLLATE ci_ai NOT NULL,
  url                  text        NOT NULL,
  credential_encrypted bytea       NOT NULL,
  created_at           timestamptz NOT NULL DEFAULT clock_timestamp(),
  tools_read_at        timestamptz NOT NULL,
  CONSTRAINT servers_pkey PRIMARY KEY (id),
  CONSTRAINT servers_name_key UNIQUE (name),
  CONSTRAINT servers_name_length_check CHECK (char_length(name) <= 100),
  CONSTRAINT servers_url_length_check CHECK (char_length(url) <= 2048)
);

CREATE TABLE tools (
  id                     uuid        NOT NULL,
  servers_id             uuid        NOT NULL,
  name                   text        NOT NULL,
  description            text        NULL,
  input_schema           jsonb       NOT NULL,
  annotations            jsonb       NULL,
  derived_classification smallint    NOT NULL,
  is_active              boolean     NOT NULL DEFAULT true,
  discovered_at          timestamptz NOT NULL DEFAULT clock_timestamp(),
  retired_at             timestamptz NULL,
  CONSTRAINT tools_pkey PRIMARY KEY (id),
  CONSTRAINT tools_servers_id_fkey FOREIGN KEY (servers_id) REFERENCES servers (id) ON DELETE RESTRICT,
  CONSTRAINT tools_servers_id_name_key UNIQUE (servers_id, name),
  CONSTRAINT tools_derived_classification_check CHECK (derived_classification BETWEEN 1 AND 4),
  CONSTRAINT tools_active_retired_check CHECK (is_active = (retired_at IS NULL))
);

-- El nombre de una herramienta es único entre las activas de todos los servidores.
CREATE UNIQUE INDEX tools_name_active_key ON tools (name) WHERE is_active;

GRANT SELECT, INSERT ON servers, tools TO hp_gateway;
-- hp_bff no lee la credencial (AD-10): solo las columnas públicas de servers.
GRANT SELECT (id, name, url, created_at, tools_read_at) ON servers TO hp_bff;
GRANT SELECT ON tools TO hp_bff;
