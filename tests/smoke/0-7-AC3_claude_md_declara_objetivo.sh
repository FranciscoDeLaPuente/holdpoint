#!/usr/bin/env bash
# AC-3 (historia 0.7): deploy/claude-code/CLAUDE.md contiene la instrucción literal de declarar el
# objetivo con declare_goal y pasar el identificador en cada llamada.
# Siempre comprueba además que rechaza copias sin la instrucción o alteradas.
set -euo pipefail
raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
real="$raiz/deploy/claude-code/CLAUDE.md"
frase='Al empezar una tarea, declara tu objetivo con `declare_goal` y pasa el identificador que devuelve en cada llamada'

comprobar() { grep -qF -- "$frase" "$1"; }

[ -f "$real" ] || { echo "FALLO: no existe deploy/claude-code/CLAUDE.md"; exit 1; }

{
  tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
  printf '# Agente\n\nHaz lo que te pidan.\n' > "$tmp/sin_instruccion.md"
  printf 'Al empezar una tarea, declara tu objetivo y pasa el identificador.\n' > "$tmp/alterada.md"
  : > "$tmp/vacio.md"
  for c in "$tmp"/*.md; do
    if comprobar "$c"; then echo "FALLO: se acepta la copia rota $(basename "$c")"; exit 1; fi
  done
  comprobar "$real" || { echo "FALLO: el fichero real no cumple AC-3"; exit 1; }
  echo "OK autoprueba AC-3"
}

comprobar "$real" || { echo "FALLO: falta la instrucción de declare_goal en CLAUDE.md"; exit 1; }
echo "OK AC-3"
