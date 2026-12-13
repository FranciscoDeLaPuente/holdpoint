-- Roles de los escritores de la base de datos (AD-3, AD-22): hp_gateway y hp_bff.
-- Las contraseñas llegan como variables de DbUp ($HP_GATEWAY_DB_PASSWORD$ y $HP_BFF_DB_PASSWORD$):
-- nunca se escriben en este fichero.
CREATE ROLE hp_gateway LOGIN PASSWORD '$HP_GATEWAY_DB_PASSWORD$';
CREATE ROLE hp_bff LOGIN PASSWORD '$HP_BFF_DB_PASSWORD$';

DO $$
BEGIN
  EXECUTE format('GRANT CONNECT ON DATABASE %I TO hp_gateway, hp_bff', current_database());
END
$$;

GRANT USAGE ON SCHEMA public TO hp_gateway, hp_bff;
