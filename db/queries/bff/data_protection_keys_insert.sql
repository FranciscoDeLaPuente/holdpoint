-- Guarda una clave de Data Protection (IXmlRepository.StoreElement). friendly_name es único.
INSERT INTO data_protection_keys (id, friendly_name, xml)
VALUES (@id, @friendlyName, @xml);
