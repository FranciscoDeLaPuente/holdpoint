-- Bloquea un servidor hasta el final de la transacción, para que sus relecturas vayan una detrás de otra,
-- y devuelve lo que hace falta para conectar. No frena las lecturas ni las claves foráneas de tools.
SELECT url, credential_encrypted AS credentialencrypted FROM servers WHERE id = @id FOR NO KEY UPDATE;
