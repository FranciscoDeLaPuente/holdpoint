-- Retira una herramienta que el servidor ya no ofrece; la fila se conserva.
UPDATE tools SET is_active = false, retired_at = clock_timestamp() WHERE id = @id;
