-- Historia 1.3: permisos por columnas para la relectura de las herramientas. La gateway no puede cambiar
-- el nombre, la URL ni la credencial de un servidor, ni el nombre de una herramienta, ni tool_settings.
GRANT UPDATE (tools_read_at) ON servers TO hp_gateway;
GRANT UPDATE (description, input_schema, annotations, derived_classification, is_active, retired_at) ON tools TO hp_gateway;
