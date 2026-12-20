-- Claves de Data Protection del bff (AD-14): la cookie del panel sigue valiendo tras reiniciar el bff.
-- Las guarda y las lee solo hp_bff; hp_gateway no tiene ningún permiso sobre la tabla.
CREATE TABLE data_protection_keys (
  id            uuid        NOT NULL,
  friendly_name text        NOT NULL,
  xml           text        NOT NULL,
  created_at    timestamptz NOT NULL DEFAULT clock_timestamp(),
  CONSTRAINT data_protection_keys_pkey PRIMARY KEY (id),
  CONSTRAINT data_protection_keys_friendly_name_key UNIQUE (friendly_name)
);

GRANT SELECT, INSERT ON data_protection_keys TO hp_bff;
