-- Inserta un servidor con su credencial ya cifrada.
INSERT INTO servers (id, name, url, credential_encrypted, tools_read_at)
VALUES (@id, @name, @url, @credentialEncrypted, clock_timestamp());
