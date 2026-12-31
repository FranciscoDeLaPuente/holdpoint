-- Inserta una herramienta activa de un servidor, con su clasificación derivada.
INSERT INTO tools (id, servers_id, name, description, input_schema, annotations, derived_classification, is_active)
VALUES (@id, @serversId, @name, @description, @inputSchema::jsonb, @annotations::jsonb, @derivedClassification, true);
