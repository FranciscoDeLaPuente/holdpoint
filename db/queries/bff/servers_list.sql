-- Lista los servidores por nombre con el número de herramientas activas de cada uno (sin la credencial).
SELECT s.id,
       s.name,
       s.url,
       (SELECT count(*)::int FROM tools t WHERE t.servers_id = s.id AND t.is_active) AS toolcount,
       s.tools_read_at AS toolsreadat
FROM servers s
ORDER BY s.name, s.id;
