-- Devuelve cuáles de los nombres dados ya existen como herramienta activa en algún servidor.
SELECT name FROM tools WHERE is_active AND name = ANY(@names);
