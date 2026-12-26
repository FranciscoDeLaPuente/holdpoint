---
title: 'Validación del alta: carácter nulo en el nombre y URL sin esquema'
type: 'bugfix'
created: '2026-12-26'
status: 'done'
route: 'dispatch'
---

# Validación del alta de un servidor (Issues #90 y #91)

Fallos de la prueba exploratoria de la historia 1.1. Alcance aprobado por Francisco el 2026-12-26.

## Comportamiento

**#90, gateway.** `POST /internal/servers` con el carácter nulo (U+0000) en el nombre o en la URL, en cualquier posición, responde `400 invalid_request` (código 19). No conecta con el servidor MCP ni guarda nada. Hoy el nombre da 500, porque PostgreSQL no admite ese carácter.

**#91, panel.** Al enviar el alta (botón o `Intro`) con una URL que no empieza por `http://` o `https://`:

- Bajo el campo URL aparece «Escribe una URL que empiece por http:// o https://.» y el foco va a ese campo.
- No se envía ninguna petición, y los tres campos conservan su valor, también la credencial.
- El aviso no sale mientras se escribe, solo al enviar, y desaparece al cambiar la URL.
- «Registrar» no se desactiva por esto: sigue activo con los tres campos rellenos y dentro de su longitud.
- Se admiten espacios alrededor (la gateway los recorta) y el esquema en mayúsculas (`HTTPS://`).
- Con la URL corregida, el envío funciona como antes.
- El error del intento anterior (aviso general o nombre repetido) se retira y no vuelve al corregir la URL.

## Fuera

- Validar el resto de la URL en el panel: lo hace la gateway.
- Conservar nombre y URL si la sesión caduca al registrar: va a las líneas futuras del PRD (§7.3).

## Pruebas

En ficheros nuevos; las congeladas de la historia 1.1 no se tocan.

- `tests/Holdpoint.Gateway.Tests/RegistrationNullCharacterTests.cs` (integración)
- `src/panel/src/servers.url.test.tsx` y, tras la revisión, `src/panel/src/servers.url.review.test.tsx`

## Código

- `src/Holdpoint.Gateway/Core/RegistrationService.cs` (`Validate`)
- `src/panel/src/components/ServerForm/ServerForm.tsx`, con su historia `InvalidUrl`, y `src/panel/src/i18n/es.json` (`serverForm.invalidUrl`)
- `src/panel/src/pages/ServerNew/ServerNew.tsx` (`onUrlRejected`)

## Revisión

Corregidos: el error del intento anterior se quedaba junto al aviso nuevo, y faltaban pruebas con `http://` y con el esquema sin `//`.

Sin corregir, a la espera de decisión:

- Con `Intro` desde el propio campo URL, puede que un lector de pantalla no anuncie el aviso: el error de `TextField` no es una región viva. Sin probar con un lector real.
- Anterior a este cambio: si el servidor MCP envía herramientas con datos que PostgreSQL no admite (U+0000, números desmedidos en el esquema, nombres de miles de caracteres), el alta da 500 en vez de culpar al servidor. No se guarda nada.
