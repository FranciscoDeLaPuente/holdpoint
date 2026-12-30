---
title: 'Registrar servidores MCP sin credencial'
type: 'feature'
created: '2026-12-30'
status: 'done'
route: 'dispatch'
---

# Registrar servidores MCP sin credencial (Issue #96)

Cambio de FR-3 aprobado por Francisco el 2026-12-30, con la lista de pruebas congeladas de abajo.

## Comportamiento

- **C-1.** `POST /api/servers` y `POST /internal/servers` aceptan el cuerpo sin `credential` o con `credential: null`: el servidor se registra sin credencial (`201`).
- **C-2.** Sin credencial, la gateway no envía la cabecera `Authorization` en ninguna petición al servidor.
- **C-3.** Sin credencial, `servers.credential_encrypted` queda a `NULL`. `hp_bff` sigue sin poder leer esa columna; lee `has_credential`, que genera la base de datos.
- **C-4.** `hasCredential` es `false` en la respuesta del alta y en las lecturas de un servidor sin credencial, y `true` si la tiene, también en los servidores registrados antes de este cambio.
- **C-5.** Una credencial vacía (`""`), solo con espacios, con caracteres no válidos o demasiado larga sigue dando `400`, como hasta ahora.
- **C-6.** Con credencial, nada cambia: cifrado, cabecera, errores y ausencia en respuestas y logs.
- **C-7.** Panel: «Registrar» se activa con nombre y URL. Con la credencial vacía se envía `null`. Si solo tiene espacios, «Registrar» sigue desactivado.
- **C-8.** Panel: con el código 22 y sin haber enviado credencial, el aviso es «El servidor pide una credencial. No se ha guardado nada.». Si se envió, sigue siendo «El servidor no aceptó la credencial. No se ha guardado nada.».
- **C-9.** El aviso de C-8 depende de lo que se envió, no de lo que haya en el campo cuando llega la respuesta.
- **C-10.** Bajo «Credencial» hay un texto de ayuda, que forma parte de la descripción accesible del campo: «Opcional. Déjala vacía si el servidor no la pide.». Si falla un alta que llevaba credencial (con cualquier código), pasa a decir «La credencial se ha borrado. Escríbela de nuevo si el servidor la pide.», hasta que se escribe en el campo o se vuelve a enviar. Si se envió sin ella, la ayuda no cambia. Si el campo tiene un error de longitud, el error ocupa el sitio de la ayuda. La etiqueta sigue siendo «Credencial».

La API no distingue C-8 con un código nuevo: sigue siendo `422 server_credential_rejected`.

**Efecto conocido:** tras un fallo se vacía la credencial y «Registrar» queda activo, así que se puede reintentar sin ella. La ayuda de C-10 lo advierte. Un servidor que deje leer sus herramientas sin credencial y la exija al usarlas quedaría registrado sin ella.

## Fuera

- Añadir, cambiar o quitar la credencial de un servidor ya registrado.
- Otros tipos de autenticación (OAuth, otras cabeceras).

## Pruebas

Cambios aprobados en pruebas congeladas, y nada más:

| Prueba | Cambio |
| --- | --- |
| `servers.test.tsx` › `AC10_registrar_exige_los_tres_campos…` | Solo se exigen nombre y URL |
| `RegistrationMatrixTests` › `Matriz_cuerpo_invalido_da_400…` | Se quita `falta_credential` |
| `ServerEndpointTests` › `AC10_un_cuerpo_no_valido_da_400…` | Ausente y `null` pasan a llegar a la gateway |
| `OpenApiContractTests` › `AC10b…` | No cambia; se regenera `docs/openapi.yaml` |
| `ServerContractTests` › `AC14_POST_api_servers…` | No cambia; se actualiza `docs/openapi-objetivo.yaml` |

El comportamiento nuevo va en ficheros nuevos.

## Código

- `db/migrations/V004__optional_credential.sql`: la columna admite `NULL`, y columna generada `has_credential` con `SELECT` para `hp_bff`.
- gateway: `RegistrationService`, `McpProbe` y `ServerRepository`, con la credencial anulable.
- bff: cuerpo del alta y lectura de `has_credential`.
- Panel: `ServerForm` y los textos.

## Revisión

Revisor independiente, con ejecución y mutaciones (2026-12-30). Sin fallos graves ni fugas de la credencial:

| Hallazgo | Gravedad | Decisión |
| --- | --- | --- |
| Tras un fallo, la credencial se borra y se puede reenviar sin ella sin darse cuenta | Media | Corregido con el aviso de C-10. Queda el riesgo descrito en «Efecto conocido» |
| El formulario no decía que la credencial es opcional | Media-baja | Corregido (C-10) |
| El contrato objetivo no admitía `null` | Baja | Corregido |
| Textos y documentos que daban la credencial por obligatoria, y la relectura (1.3) | Baja | Corregidos |
| Un `403` puede deberse a otra causa, y un `401` de OAuth no se resuelve con una credencial fija | Baja | Aceptado: la respuesta no permite distinguirlo |
| Con una redirección 307 o 308, .NET quita la credencial y sale el código 22 | Baja, ya existía | Aceptado: así no llega a otro destino |
| Solo espacios desactiva «Registrar» sin explicarlo | Baja, ya existía | Aceptado |

Comprobado: 134 pruebas del panel, 154 de .NET (gateway, bff, migraciones y dominio), lint, Storybook y el formulario en Chromium. Antes de añadir C-10, también el compose completo: Microsoft Learn y DeepWiki se registran sin credencial, y el servidor de ejemplo la exige.
