#!/usr/bin/env bash
# AC-6 (historia 0.5): con el compose, http://localhost:8081 sirve el panel con fallback a
# index.html y hace de proxy de /api y /hubs hacia el bff, en el mismo origen.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
# Antes de nada: el puerto 8081 del host tiene que estar libre.
if python3 -I -c 'import socket,sys; s=socket.socket(); s.settimeout(1); sys.exit(0 if s.connect_ex(("127.0.0.1",8081))==0 else 1)'; then
  fallo "el puerto 8081 está ocupado: para el compose que tengas levantado"
fi
preparar_copia

docker compose config --format json > config.json || fallo "docker compose config falla"
python3 -I - <<'PY'
import json, sys
s = (json.load(open("config.json")).get("services") or {}).get("panel")
if s is None:
    print("FALLO: el compose no define el servicio panel"); sys.exit(1)
if not any(str(p.get("published")) == "8081" for p in s.get("ports") or []):
    print("FALLO: panel no publica el puerto 8081"); sys.exit(1)
PY

docker compose up -d --build || fallo "el compose no arranca"

base="http://localhost:8081"
pedir() { # $1 = ruta; deja el cuerpo en cuerpo.txt e imprime el código HTTP
  curl -s -o cuerpo.txt -m 5 -w '%{http_code}' "$base$1" 2>/dev/null || echo "fallo"
}

# Espera a que el panel responda (hasta 300 s: el bff espera a las migraciones).
codigo=""
for _ in $(seq 1 150); do
  codigo="$(pedir /login)"
  [ "$codigo" = "200" ] && break
  sleep 2
done
[ "$codigo" = "200" ] || fallo "GET /login no responde 200 (respuesta: $codigo)"
grep -q 'id="root"' cuerpo.txt || fallo "GET /login no devuelve index.html"
cp cuerpo.txt index.html

# Fallback a index.html en cualquier ruta del panel.
for ruta in / /inbox /sessions/abc; do
  codigo="$(pedir "$ruta")"
  [ "$codigo" = "200" ] || fallo "GET $ruta no responde 200 (respuesta: $codigo)"
  cmp -s cuerpo.txt index.html || fallo "GET $ruta no devuelve index.html"
done

# /api llega al bff: sin cookie, 401 con code 13 y no index.html.
codigo="$(pedir /api/auth/me)"
[ "$codigo" = "401" ] || fallo "GET /api/auth/me no responde 401 (respuesta: $codigo)"
python3 -I -c 'import json,sys; b=json.load(open("cuerpo.txt")); sys.exit(0 if b.get("code")==13 else 1)' \
  || fallo "GET /api/auth/me no devuelve code 13: $(head -c 300 cuerpo.txt)"

# /hubs llega al bff (que no tiene hub todavía): no se sirve index.html.
codigo="$(pedir /hubs/panel)"
case "$codigo" in 401|404) ;; *) fallo "GET /hubs/panel no llega al bff (respuesta: $codigo)";; esac
grep -q 'id="root"' cuerpo.txt && fallo "GET /hubs/panel devuelve index.html"

# Un asset que no existe da 404, no index.html.
codigo="$(pedir /assets/no-existe.js)"
[ "$codigo" = "404" ] || fallo "GET /assets/no-existe.js no responde 404 (respuesta: $codigo)"

# Entrar a través de :8081 con un usuario de .env.example y usar la cookie en el mismo origen.
cargar_entorno
python3 -I -c 'import json,os; print(json.dumps({"username": os.environ["HP_USERS__0__NAME"], "password": os.environ["HP_USERS__0__PASSWORD"]}))' > login.json
codigo="$(curl -s -o cuerpo.txt -m 5 -w '%{http_code}' -c cookies.txt -H 'Content-Type: application/json' \
  --data-binary @login.json "$base/api/auth/login" 2>/dev/null || echo "fallo")"
[ "$codigo" = "200" ] || fallo "POST /api/auth/login no responde 200 (respuesta: $codigo): $(head -c 300 cuerpo.txt)"
grep -q 'hp_session' cookies.txt || fallo "POST /api/auth/login no deja la cookie hp_session"
codigo="$(curl -s -o cuerpo.txt -m 5 -w '%{http_code}' -b cookies.txt "$base/api/auth/me" 2>/dev/null || echo "fallo")"
[ "$codigo" = "200" ] || fallo "GET /api/auth/me con la cookie no responde 200 (respuesta: $codigo)"
python3 -I -c 'import json,os,sys; b=json.load(open("cuerpo.txt")); sys.exit(0 if b.get("username")==os.environ["HP_USERS__0__NAME"] else 1)' \
  || fallo "GET /api/auth/me no devuelve el usuario que entró: $(head -c 300 cuerpo.txt)"

echo "OK AC-6"
