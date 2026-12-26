-- Lista las herramientas activas de un servidor, por nombre.
SELECT id, name, description, derived_classification AS classification
FROM tools
WHERE servers_id = @serversId
  AND is_active
ORDER BY name, id;
