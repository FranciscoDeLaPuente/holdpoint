#!/usr/bin/env bash
# AC-1b (historia 1.1, spec 1.1.2): con el compose y `sample-server`, entrar como `admin` y hacer
# `POST /api/servers` por 127.0.0.1:8081/api con «Gestor de tareas», `http://sample-server:8080/mcp` y su
# token responde 201 con cinco herramientas y sin la credencial en la respuesta.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
# Antes de nada: el puerto 8081 del host tiene que estar libre.
if python3 -I -c 'import socket,sys; s=socket.socket(); s.settimeout(1); sys.exit(0 if s.connect_ex(("127.0.0.1",8081))==0 else 1)'; then
  fallo "el puerto 8081 está ocupado: para el compose que tengas levantado"
fi
preparar_copia
cargar_entorno

docker compose up -d --build || fallo "el compose no arranca"
[ "$(esperar_migraciones)" = "0" ] || fallo "migrations no terminó con éxito"
esperar_postgres

base="http://127.0.0.1:8081/api"
python3 -I -c 'import json,os; print(json.dumps({"username": os.environ["HP_USERS__0__NAME"], "password": os.environ["HP_USERS__0__PASSWORD"]}))' > login.json

# El bff espera a las migraciones y el panel al bff: se reintenta el login hasta 300 s.
codigo=""
for _ in $(seq 1 150); do
  codigo="$(curl -s -o cuerpo.txt -m 5 -w '%{http_code}' -c cookies.txt -H 'Content-Type: application/json' \
    --data-binary @login.json "$base/auth/login" 2>/dev/null || echo "fallo")"
  [ "$codigo" = "200" ] && break
  sleep 2
done
[ "$codigo" = "200" ] || fallo "el login de admin no responde 200 (respuesta: $codigo)"

python3 -I -c 'import json,os; print(json.dumps({"name": "Gestor de tareas", "url": "http://sample-server:8080/mcp", "credential": os.environ["HP_SAMPLE_SERVER_TOKEN"]}))' > alta.json
codigo="$(curl -s -o cuerpo.txt -D cabeceras.txt -m 60 -w '%{http_code}' -b cookies.txt -H 'Content-Type: application/json' \
  --data-binary @alta.json "$base/servers" 2>/dev/null || echo "fallo")"
[ "$codigo" = "201" ] || fallo "POST /api/servers no responde 201 (respuesta: $codigo): $(head -c 300 cuerpo.txt)"

python3 -I - <<'PY'
import json, os, sys, uuid
cuerpo = open("cuerpo.txt").read()
if os.environ["HP_SAMPLE_SERVER_TOKEN"] in cuerpo:
    print("FALLO: la respuesta lleva la credencial"); sys.exit(1)
server = json.loads(cuerpo)
uuid.UUID(server["id"])
if server["name"] != "Gestor de tareas" or server.get("hasCredential") is not True:
    print("FALLO: servidor inesperado: " + cuerpo[:300]); sys.exit(1)
if len(server["tools"]) != 5:
    print("FALLO: no hay cinco herramientas: " + cuerpo[:300]); sys.exit(1)
if "/api/servers/" + server["id"] not in open("cabeceras.txt").read():
    print("FALLO: falta Location"); sys.exit(1)
PY
echo "OK AC-1b"
