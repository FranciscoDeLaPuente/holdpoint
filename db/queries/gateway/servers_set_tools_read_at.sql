-- Anota la última lectura de las herramientas de un servidor.
UPDATE servers SET tools_read_at = clock_timestamp() WHERE id = @id;
