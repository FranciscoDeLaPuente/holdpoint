---
title: 'Revisión de la épica 0: el panel solo se publica en localhost'
type: 'bugfix'
created: '2026-12-20'
status: 'done'
baseline_commit: '4964f5d37c8a106a4e4bbdd2acbf37381a42ec30'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `docker-compose.yml` publica el panel en todas las interfaces (`8081:8081`). Con las contraseñas `prueba-` públicas en el repositorio, cualquiera de la red puede entrar con `curl` y reenviar la cookie, aunque el navegador no lo permita por HTTP. El README (paso 6) invita además a abrir los puertos, cuando el PRD dice que el MVP no es para producción.

**Approach:** Publicar el panel solo en `127.0.0.1`, reescribir el paso 6 del README para decir que el MVP se usa desde la propia máquina y llevar el despliegue en red a las líneas futuras del PRD. Arreglo de la revisión adversarial de `epic/14-base`, sin Issue propio.

## Boundaries & Constraints

**Always:** El panel sigue en `http://localhost:8081`. Los humos existentes (`0-3-AC6`, `0-5-AC6`) siguen pasando. El README dice que la pasarela, cuando entre en el compose, también se publicará en `127.0.0.1:8080`. Línea futura, literal: «Despliegue en red: TLS delante del panel y de la pasarela, sin secretos de prueba y con límite de intentos de login».

**Never:** Ni TLS, ni límite de intentos, ni cambios en el bff, el panel o la gateway. No se tocan la arquitectura ni las épicas.

**Decisiones (Francisco):**
- 2026-12-20: opción B. El MVP es local, como dice el PRD; el despliegue en red queda como línea futura, porque es una ampliación de alcance y el proyecto es un ejercicio, no un producto de mercado.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Puerto en todas las interfaces | `ports: ["8081:8081"]` o `host_ip` `0.0.0.0` | El humo nuevo falla | — |
| Puerto en localhost | `ports: ["127.0.0.1:8081:8081"]` | El humo nuevo pasa | — |

</frozen-after-approval>

## Code Map

- `docker-compose.yml` (servicio `panel`, `ports`) -- único puerto publicado hoy.
- `tests/smoke/0-3-AC6_sin_puertos_ni_montajes.sh` -- patrón: `docker compose config --format json` y `python3 -I`; mira `published`, no `host_ip`.
- `tests/smoke/lib/comun.sh` -- `preparar_copia` y `fallo` para un humo con compose sin levantarlo.
- `README.md` (paso «6. Abrir el acceso desde otras máquinas» y su aviso) -- se reescribe.
- `_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md` (§7.3 Líneas futuras) -- se añade la línea.

## Tasks & Acceptance

**Execution:**
- [x] `tests/smoke/epic-0-AC1_puertos_solo_en_localhost.sh` -- humo con `docker compose config`: todo puerto publicado lleva `host_ip` `127.0.0.1`.
- [x] `docker-compose.yml` -- `"127.0.0.1:8081:8081"`.
- [x] `README.md` -- paso 6 reescrito.
- [x] `prd.md` §7.3 -- la línea futura.

**Acceptance Criteria:**
- AC-1. Given `docker compose config`, when el humo recorre los servicios, then todo puerto publicado lleva `host_ip` `127.0.0.1`.
- AC-2. Given el README, when el humo lo lee, then el paso 6 ya no da órdenes de cortafuegos para abrir `8080` ni `8081` y dice que el MVP se usa desde la propia máquina; y `prd.md` §7.3 contiene la línea futura literal.

## Implementation Notes

## Spec Change Log

## Review Triage Log

Revisión con cuatro capas (blind, edge, verification-gap, secretos) del diff sobre `4964f5d`.

- patch (código): la viñeta «Dos puertos publicados» del README (§2.4) afirmaba en presente que `8080` está publicado; ahora dice `8081` y, cuando entre la pasarela, `8080`. (blind)
- patch (pruebas, aprobado por Francisco el 2026-12-20; los cambia el autor de pruebas):
  - `epic-0-AC1`: un puerto sin `published` (`"8081"`) se publica en todas las interfaces y el humo se lo saltaba (comprobado con docker). (blind, edge)
  - `epic-0-AC1`: `-f` explícito y `--profile '*'` (sin heredar `COMPOSE_FILE` ni perder servicios con perfil) y rechazo de `network_mode: host`. (blind, edge)
  - `epic-0-AC2`: el awk del paso 6 recogía también «6. Sesiones» de las pantallas; se acota a las instrucciones de instalación. (blind, edge)
  - `epic-0-AC2`: comprueba `127.0.0.1:8080` y `127.0.0.1:8081` en el paso 6 (regla Always sin prueba). (verification-gap)
- defer: el humo de AC-2 no detecta invitaciones a abrir la red que no sean órdenes de cortafuegos ni comprueba la viñeta de §2.4; el ticket de la gateway dice «publica solo `8080`» (en `deferred-work.md`).
- reject: `config.json` en la raíz del repositorio (blind): `preparar_copia` hace `cd` a una copia temporal. Secretos: sin hallazgos.

## Verification

**Commands:**
- `for s in tests/smoke/epic-0-*.sh tests/smoke/0-3-AC6_*.sh tests/smoke/0-5-AC6_*.sh; do bash "$s"; done` -- expected: código 0 en todos.
- `gitleaks git . --config .gitleaks.toml --redact` -- expected: «no leaks found».
