#!/usr/bin/env bash
# AC-2 (revisión de la épica 0): el paso 6 del README ya no da órdenes de cortafuegos para abrir
# 8080 ni 8081 y dice que el MVP se usa desde la propia máquina; y el PRD (§7.3) contiene la
# línea futura literal.
set -euo pipefail
raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
readme="$raiz/README.md"
prd="$raiz/_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md"
errores=0
mal() { echo "FALLO: $*"; errores=1; }

# Paso 6 de las instrucciones de instalación: dentro de la sección 1.4 (hasta la siguiente
# cabecera `## ` o `### `; las `####` no cuentan), desde la línea `**6. ` hasta la del paso 7. Así no recoge la
# «**6. Sesiones**» de las pantallas, y no depende del título del paso.
paso6="$(awk '/^###? .*1\.4\. Instrucciones de instalación/{s=1;next} s&&/^###? /{s=0} s&&/^\*\*6\. /{d=1} s&&/^\*\*7\. /{d=0} d' "$readme")"
[ -n "$paso6" ] || mal "no se encuentra el paso 6 del README"

if grep -Eqi 'ufw|New-NetFirewallRule|netsh|iptables|firewall-cmd' <<<"$paso6"; then
  mal "el paso 6 del README aún da órdenes de cortafuegos"
fi
if ! tr '\n' ' ' <<<"$paso6" | grep -Eq 'MVP[^.]*propia máquina'; then
  mal "el paso 6 del README no dice que el MVP se usa desde la propia máquina"
fi

# La pasarela irá en 127.0.0.1:8080 (regla Always) y el panel en 127.0.0.1:8081.
for dir in 127.0.0.1:8080 127.0.0.1:8081; do
  grep -Fq -- "$dir" <<<"$paso6" || mal "el paso 6 del README no menciona $dir"
done

# Línea futura literal, dentro de §7.3.
linea='Despliegue en red: TLS delante del panel y de la pasarela, sin secretos de prueba y con límite de intentos de login'
seccion="$(awk '/^### 7\.3 /{d=1;next} /^### /{d=0} d' "$prd")"
grep -Fq -- "$linea" <<<"$seccion" || mal "el PRD §7.3 no contiene la línea futura de despliegue en red"

[ "$errores" -eq 0 ] || exit 1
echo "OK AC-2"
