-- Historia 1.2: ajustes del administrador sobre una herramienta (FR-6, FR-8). Los escribe solo el bff (AD-3).
CREATE TABLE tool_settings (
  tools_id                uuid        NOT NULL,
  classification_override smallint    NULL,
  policy_override         smallint    NULL,
  updated_by              text        NOT NULL,
  updated_at              timestamptz NOT NULL DEFAULT clock_timestamp(),
  CONSTRAINT tool_settings_pkey PRIMARY KEY (tools_id),
  CONSTRAINT tool_settings_tools_id_fkey FOREIGN KEY (tools_id) REFERENCES tools (id) ON DELETE RESTRICT,
  CONSTRAINT tool_settings_classification_override_check CHECK (classification_override BETWEEN 1 AND 4),
  CONSTRAINT tool_settings_policy_override_check CHECK (policy_override BETWEEN 1 AND 3)
);

GRANT SELECT, INSERT, UPDATE ON tool_settings TO hp_bff;
GRANT SELECT ON tool_settings TO hp_gateway;
