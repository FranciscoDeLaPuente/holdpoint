-- Lista las herramientas guardadas de un servidor, activas y retiradas, para compararlas con las declaradas.
SELECT id, name, derived_classification AS derivedclassification, is_active AS isactive
FROM tools
WHERE servers_id = @serversId;
