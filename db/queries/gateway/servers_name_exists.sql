-- Indica si ya hay un servidor con ese nombre (sin distinguir mayúsculas ni acentos, por la intercalación ci_ai).
SELECT EXISTS (SELECT 1 FROM servers WHERE name = @name);
