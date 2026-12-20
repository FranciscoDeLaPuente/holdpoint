---
title: 'Historia 0.6 (1 de 2): roles por endpoint en el bff'
type: 'feature'
created: '2026-12-20'
status: 'done'
baseline_commit: 'a1681e412c18f571c6e150d734e4402f5f11d9b9'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
  - '{project-root}/docs/api.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El bff exige sesión en todo salvo el login, pero nada obliga a que cada endpoint declare los roles que exige: una operación nueva podría quedar sin control de rol (FR-2, AD-14).

**Approach:** Un atributo que declara los roles de un endpoint con `Role` de `Domain`, aplicado a `logout` y `me`, y una prueba que recorre todos los endpoints y falla si alguno, salvo el login, no los declara. Primera de las dos specs de la historia 0.6 (Issue #28); la segunda es el panel.

## Boundaries & Constraints

**Always:** Los roles se declaran con el enumerado `Role`, nunca con números o nombres escritos a mano. «Cualquiera» de `docs/api.md` (`logout` y `me`) son los tres roles. Sin el rol, `403` con `ErrorCode.Forbidden` (12) y `ProblemDetails`, por el evento de la cookie que ya existe. Sin sesión, sigue el `401` con `code` 13. `docs/openapi.yaml` se regenera si cambia.

**Never:** Ningún endpoint de negocio nuevo en `src/`. Ningún cambio en el panel. Ni políticas con nombre ni manejadores de autorización propios: basta `Roles` de ASP.NET Core.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Rol que falta | `auditor` llama a un endpoint solo de Admin | `403`, `code` 12, `codeDesc` `forbidden` | Sin cuerpo de la operación |
| Rol presente | `admin` llama a un endpoint solo de Admin | `200` | — |
| Varios roles | `todo` llama a un endpoint de cada rol | `200` en los tres | — |
| Sin sesión en endpoint con rol | Sin cookie | `401` con `code` 13, no `403` | — |
| `[Authorize]` sin roles | Endpoint declarado así | La prueba de AC-1 falla y lo nombra | — |
| `[AllowAnonymous]` fuera del login | Endpoint declarado así | La prueba de AC-1 falla y lo nombra | — |

**Decisiones (Francisco):**
- 2026-12-20: la historia 0.6 se divide en dos specs (bff y panel), en la misma rama `task/28-navegar-segun-mis-roles`; esta es la primera.

</frozen-after-approval>

## Code Map

- `src/Holdpoint.Bff/Program.cs` -- `FallbackPolicy` con usuario autenticado y `OnRedirectToAccessDenied` → `403` con `ErrorCode.Forbidden`: ya existen y se conservan.
- `src/Holdpoint.Bff/Controllers/AuthController.cs` -- `logout` y `me` pasan de `[Authorize]` a los tres roles; `login` sigue `[AllowAnonymous]`.
- `src/Holdpoint.Bff/Transformers/UserTransformer.cs` -- los roles viajan como claims `ClaimTypes.Role` con el número (`"1"`); el atributo escribe `Roles` con esos números.
- `src/Holdpoint.Domain/Enums/Role.cs` -- `Admin = 1`, `Approver = 2`, `Auditor = 3`. No se toca.
- `tests/Holdpoint.Bff.Tests/BffFactory.cs`, `AuthTests.cs` -- bff en memoria con los cuatro usuarios de prueba (`admin`, `responsable`, `auditor`, `todo`) y su patrón de login.
- `tests/Holdpoint.Bff.Tests/OpenApiContractTests.cs` -- prueba de contrato; `HP_UPDATE_OPENAPI=1` reescribe `docs/openapi.yaml`.
- `docs/api.md` (API REST del panel) -- rol de cada operación.

## Tasks & Acceptance

**Execution:**
- [x] `src/Holdpoint.Bff/Controllers/RequireRolesAttribute.cs` -- `[RequireRoles(params Role[])]`, derivado de `AuthorizeAttribute`, que rellena `Roles` con los números.
- [x] `src/Holdpoint.Bff/Controllers/AuthController.cs` -- `logout` y `me` con `Role.Admin`, `Role.Approver` y `Role.Auditor`.
- [x] `tests/Holdpoint.Bff.Tests/` -- AC-1 a AC-3 y las filas de la matriz, con controllers de sonda solo en las pruebas.
- [x] `docs/openapi.yaml` -- regenerado si cambia.

**Acceptance Criteria:**
- AC-1. Given los controllers del bff, when una prueba recorre todos los endpoints, then falla si alguno, salvo `POST /api/auth/login`, no declara los roles que exige.
- AC-2. Given un usuario sin el rol que exige un endpoint, when lo llama, then recibe `403` con `code` 12 (`forbidden`).
- AC-3. Given un usuario con varios roles, when entra, then sus claims tienen todos sus roles y puede llamar a un endpoint de cada uno.

## Implementation Notes

- Las pruebas de las filas de la matriz se pidieron antes de Green y pasaron por rojo. Las filas de `[Authorize]` sin roles y `[AllowAnonymous]` fuera del login comprueban una función del proyecto de pruebas, así que incluyen un control con `RequireRolesAttribute` para no estar en verde antes de la implementación.
- Las sondas (`/test/admin`, `/test/approver`, `/test/auditor` y `/test/claims`) viven en `tests/Holdpoint.Bff.Tests/RoleProbes.cs`. AC-1 solo mira los controllers del ensamblado del bff, así que no las cuenta.
- `docs/openapi.yaml` no cambia: el `403` no puede darse en `me` ni en `logout`, porque `UserStore` no admite usuarios sin roles.
- Cambios de pruebas tras la revisión, aprobados por Francisco el 2026-12-20: `me` y `logout` con cada rol suelto, y `CheckEndpoint` solo acepta números de `Role` definidos.

## Spec Change Log

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | gap, blind | Ninguna prueba llama a `me` ni a `logout` como `responsable` (solo Approver): quitar `Role.Approver` del atributo no rompería nada | medium | patch (pruebas) | `AuthTests` usa `todo` y `auditor`; el humo de 0.5 usa `admin`; las pruebas nuevas solo tocan las sondas |
| 2 | blind, edge | `CheckEndpoint` acepta cualquier `Roles` no vacío, como `[Authorize(Roles = "Admin")]`, que deja fuera a todos porque los claims llevan números | low | patch (pruebas) | `RoleProbes.cs`: solo comprueba `!string.IsNullOrWhiteSpace(a.Roles)`; la spec exige declarar los roles con `Role` |
| 3 | edge | `AllowMultiple = true`: dos `[RequireRoles]` apilados se combinan con Y, en contra del comentario «basta con uno cualquiera» | low | patch | ASP.NET Core exige cada `IAuthorizeData` por separado; el arreglo es `AllowMultiple = false` |
| 4 | blind, edge | AC-1 solo recorre controllers: el hub de la épica 3 y cualquier `Map*` quedarían fuera | low | defer | `IsBffController` filtra por `ControllerActionDescriptor`; hoy solo `MapOpenApi`, anónimo y en desarrollo. AC-1 dice «los controllers del bff» |
| 5 | blind, edge | `[RequireRoles()]` sin roles deja `Roles` vacío, como un `[Authorize]` simple | low | rechazado | La prueba de AC-1 lo marca como «no declara los roles que exige»; el arreglo añade una guarda |
| 6 | blind, edge | Un valor de `Role` no definido (`(Role)99`) da `403` a todos | low | rechazado | Improbable: hay que forzar el cast; el arreglo añade una guarda |
| 7 | edge | Si el login perdiera `[AllowAnonymous]`, AC-1 seguiría en verde | false | rechazado | `AuthTests` AC-1 entra sin sesión y espera `200`: fallaría |
| 8 | edge | Un usuario al que se le quita un rol conserva la cookie con el rol viejo hasta 8 h | low | rechazado | Anterior a esta historia y ya rechazado en 0.5.1 (hallazgo 13): los usuarios solo cambian al reiniciar |
| 9 | blind | `me` y `logout` no declaran `403` en el contrato | false | rechazado | No puede darse: aceptan los tres roles y `UserStore` no admite usuarios sin roles |
| 10 | blind | Las pruebas de AC-2 y AC-3 repiten filas de la matriz y cada una arranca su fábrica | low | rechazado | La spec pide una prueba por criterio y por fila; coste de unos milisegundos |
| 11 | blind | La fila «sin cuerpo de la operación» solo busca el marcador en la respuesta | low | rechazado | La autorización corta antes de la acción; un contador en la sonda no añade nada al criterio |
| 12 | blind | Línea sobrante `_ = new RequireRolesAttribute(Role.Admin)` en una prueba de la matriz | low | rechazado | Cosmético, en una prueba congelada |
| 13 | blind | `using` sin uso en `RoleProbes.cs` | low | rechazado | Cosmético; la compilación no da avisos por ello |
| 14 | blind | Nada comprueba el tipo de claim de rol tras leer la cookie | false | rechazado | Las sondas entran con login y cookie reales: si el tipo cambiara, AC-2 y AC-3 fallarían |
| 15 | blind | El número del rol se formatea con `InvariantCulture` en el atributo y sin cultura en `UserTransformer` | low | rechazado | Un entero positivo da el mismo texto en cualquier cultura; el arreglo añade un ayudante |
| 16 | secrets | Sin hallazgos | — | — | La contraseña de las pruebas se genera en cada ejecución |

## Design Notes

AC-2 y AC-3 necesitan endpoints de un solo rol, que aún no existen: controllers de sonda en el proyecto de pruebas, añadidos con `AddApplicationPart` desde la fábrica, uno por rol (`/test/admin`, `/test/approver`, `/test/auditor`). AC-1 recorre los `RouteEndpoint` de `EndpointDataSource` del bff real (sin sondas) y, para cada uno, exige algún `IAuthorizeData` con `Roles` no vacío, o `IAllowAnonymous` solo en `POST /api/auth/login`. Para que AC-1 pueda ver fallar los casos de la matriz, la comprobación de un endpoint es una función del proyecto de pruebas que la prueba aplica también a endpoints construidos a mano. Con `RequireRoles(Role.Admin, Role.Auditor)`, `Roles` es `"1,3"`, que ASP.NET Core lee como «cualquiera de ellos».

## Verification

**Commands:**
- `PATH=~/.dotnet:$PATH dotnet test` -- expected: todo en verde, contrato OpenAPI incluido.
- `for s in tests/smoke/0-5-AC10*.sh; do PATH=~/.dotnet:$PATH bash "$s"; done` -- expected: código 0.
