-- Actualiza una herramienta con lo que declara ahora el servidor; si estaba retirada, la reactiva.
UPDATE tools
SET description = @description,
    input_schema = @inputSchema::jsonb,
    annotations = @annotations::jsonb,
    derived_classification = @derivedClassification,
    is_active = true,
    retired_at = NULL
WHERE id = @id;
