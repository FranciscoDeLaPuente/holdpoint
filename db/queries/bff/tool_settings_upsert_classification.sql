-- Guarda la clasificación que corrige el administrador y devuelve la herramienta como queda; sin filas si no está activa (FR-8).
-- No escribe policy_override. Es una sola sentencia: no bloquea `tools` ni espera a una relectura en curso.
WITH saved AS (
  INSERT INTO tool_settings (tools_id, classification_override, updated_by)
  SELECT id, @classification, @updatedBy
  FROM tools
  WHERE id = @id
    AND is_active
  ON CONFLICT (tools_id) DO UPDATE
    SET classification_override = excluded.classification_override,
        updated_by = excluded.updated_by,
        updated_at = clock_timestamp()
  RETURNING tools_id, classification_override, policy_override
)
SELECT t.id, t.name, t.description, t.derived_classification AS classification,
       s.classification_override AS classificationoverride, s.policy_override AS policyoverride
FROM saved s
JOIN tools t ON t.id = s.tools_id;
