-- Devuelve cuáles de los nombres dados están activos como herramienta de otro servidor.
SELECT name FROM tools WHERE is_active AND name = ANY(@names) AND servers_id <> @serversId;
