-- #96: la credencial de un servidor es opcional. Sin ella, la columna queda a NULL.
ALTER TABLE servers ALTER COLUMN credential_encrypted DROP NOT NULL;

-- La genera la base: así no puede contradecir a la columna cifrada, y vale para los servidores ya registrados.
ALTER TABLE servers ADD COLUMN has_credential boolean NOT NULL
  GENERATED ALWAYS AS (credential_encrypted IS NOT NULL) STORED;

-- hp_bff sigue sin leer la credencial (AD-10): solo si la hay.
GRANT SELECT (has_credential) ON servers TO hp_bff;
