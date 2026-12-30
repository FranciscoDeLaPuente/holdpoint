-- Lista las herramientas activas de un servidor, por nombre, con los ajustes manuales del administrador si los hay.
SELECT t.id, t.name, t.description, t.derived_classification AS classification,
       s.classification_override AS classificationoverride, s.policy_override AS policyoverride
FROM tools t
LEFT JOIN tool_settings s ON s.tools_id = t.id
WHERE t.servers_id = @serversId
  AND t.is_active
ORDER BY t.name, t.id;
