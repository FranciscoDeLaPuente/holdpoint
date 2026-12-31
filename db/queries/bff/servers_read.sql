-- Lee un servidor por su id (sin la credencial).
SELECT id, name, url, tools_read_at AS toolsreadat, has_credential AS hascredential
FROM servers
WHERE id = @id;
