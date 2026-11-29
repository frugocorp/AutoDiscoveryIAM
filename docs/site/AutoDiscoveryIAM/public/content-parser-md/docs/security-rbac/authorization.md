---
[slug]: authorization
[title]: Autorización con niveles de acceso
[description]: Niveles de acceso, permisos descubiertos automáticamente y los dos ejes de autorización independientes.
[keywords]: autorización, permisos, roles, RBAC, niveles de acceso
---

# Autorización con niveles de acceso

Todo endpoint queda protegido por RBAC estándar salvo que se marque explícitamente con uno de estos atributos (vía `.WithMetadata(...)` en su `*EndPoint.cs`):

| Atributo                              | Quién pasa                                                                                                                                          | Uso típico                                                                                                                                                                    |
| ------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `[PermissionsNotRequired(reason)]`    | Cualquier usuario autenticado (o incluso sin autenticar, en endpoints públicos como login/registro)                                                 | Endpoints self-service: perfil propio, cambio de contraseña propia, 2FA propio, registro público — la autorización es "es tuyo", no basada en rol.                            |
| `[RequiresDevelopmentAccess(reason)]` | Solo `User.IsDevelopment == true`                                                                                                                   | Herramientas de diagnóstico internas. Ni `IsAdmin` ni `IsSuAdmin` alcanzan.                                                                                                   |
| `[RequiresSuAdminAccess(reason)]`     | `User.IsDevelopment == true` **o** `IsSuAdmin == true`                                                                                              | Las pocas operaciones que nunca deben depender de un rol: cambiar el `IsAdmin` de otro usuario, limpiar las relaciones ocultas de un rol, ejecutar un cambio de correo y enviar el correo de prueba de SMTP. `IsAdmin` no alcanza. |
| `[RequirePermissions(note)]`          | Igual que sin atributo                                                                                                                              | Solo documentación/intención explícita — en runtime se comporta exactamente igual que no tener ningún atributo. Puede asignarse sin problema al rol default de auto-registro. |
| _(sin atributo)_                      | Usuario con un rol que tenga el `Permission` de este endpoint asignado, **o** cualquier usuario con `IsAdmin`/`IsDevelopment`/`IsSuAdmin` en `true` | RBAC estándar. Los 3 flags especiales saltan esta validación por completo, sin importar roles/permisos.                                                                       |

**`IsAdmin`, `IsDevelopment` e `IsSuAdmin` son columnas booleanas en `User`**, evaluadas directamente por `AuthorizationMiddleware` -- con una consulta a la BD en cada request, no desde el JWT -- y no derivan de ningún rol ni permiso. Un usuario con el rol `AdminAutoDiscoveryIAM` (con todos los permisos del package) igual no puede llamar un endpoint `[RequiresSuAdminAccess]` si no tiene ese flag en `true`; y si se le revoca el flag a alguien, el efecto es inmediato en la siguiente petición, sin depender de que expire un token viejo. `IsDevelopment` e `IsSuAdmin` no tienen ningún endpoint: se marcan por acceso directo a la base de datos. `IsAdmin` además se puede cambiar con `PUT /users/{publicId}/admin-type`, que a su vez exige `[RequiresSuAdminAccess]`. Al ser el único punto del sistema sin RBAC detrás, `tests/.../SensitiveFlagMassAssignmentTests.cs` verifica que ningún endpoint público los termine leyendo del body por error. Tampoco las administra cualquiera con el permiso: editar una cuenta con flags (`PUT /users/{publicId}`, por ejemplo para cambiarle el email y luego pedir el reseteo de contraseña), aprobarla, rechazarla, reenviarle la activación, desbloquearla, desactivarla, reactivarla o cambiarle el tipo Admin exige un nivel igual o superior (`IsDevelopment` solo otro `IsDevelopment`; `IsSuAdmin`/`IsAdmin`, un `IsSuAdmin` o `IsDevelopment`); si no, responde 403. Es la misma razón por la que tampoco existe un endpoint para marcar qué rol es el default de auto-registro (`Role.IsDefaultForNewUser`, como mucho una fila a la vez) — automatizar una asignación tan sensible, con el riesgo de marcar la fila equivocada, no vale el ahorro de una consulta manual.

## Roles sembrados por defecto

El package siembra dos roles al arrancar, siempre:

- **`AdminAutoDiscoveryIAM`** — administra la app desde el primer día, sin ningún flag especial: consulta usuarios, roles y permisos; da de alta usuarios (`POST /users/by-admin`); crea, edita y restaura roles; les asigna y quita permisos; asigna roles a usuarios, aprueba o rechaza registros, desbloquea cuentas bloqueadas por intentos fallidos (`POST /users/{publicId}/unlock`), y desactiva o reactiva cuentas (`POST /users/{publicId}/deactivate` y `/reactivate`). Puede darse a sí mismo o a otros roles cualquier permiso, incluidos los de tus propios endpoints después de sincronizar. No puede cambiar `IsAdmin`/`IsDevelopment`/`IsSuAdmin` ni correr el sync: eso sigue detrás de los flags.
- **`UserDefault`** — nace sin ningún permiso. Se asigna automáticamente a todo usuario nuevo, sin importar el camino que lo crea: registro por correo (`POST /users`), alta con un proveedor externo (Google) o alta hecha por un administrador (`POST /users/by-admin`). El equipo dev le agrega los permisos que su app necesite. Puede eliminarse o renombrarse — si se reemplaza, basta con marcar `IsDefaultForNewUser=true` en el rol sustituto directamente en la base de datos. Si ningún rol activo tiene la marca, el usuario nuevo nace sin roles.

La API rechaza asignar, vía `RolePermission`, un permiso `[RequiresDevelopmentAccess]`/`[RequiresSuAdminAccess]` a un rol que ya tiene `IsDefaultForNewUser=true`. **Esto no cubre el camino inverso**: como `IsDefaultForNewUser` solo se marca por acceso directo a la base de datos (sin endpoint, ver arriba), nada en la aplicación puede impedir que alguien marque como default un rol que _ya_ tenía esos permisos asignados desde antes. Es el mismo nivel de confianza que ya se le da a quien administra la base de datos para el resto de asignaciones sensibles — no es un hueco explotable por un usuario, solo una operación manual que hay que hacer con cuidado.

## Primer usuario con privilegios

No hay ningún admin real sembrado. Las cuentas de ejemplo con contraseña pública solo se crean si las pides con `SeedAutoDiscoveryIAMDefaultDataAsync(includeDevelopmentUsers: true)` y el ambiente es `Development`/`Testing`; en cualquier otro ambiente se ignora el opt-in, y si esas cuentas existen activas se registra un log crítico al arrancar — ver [Credenciales de desarrollo por defecto](/references/development/dev-credentials)). El registro público (`POST /users`, o alta automática por login social) siempre crea usuarios sin rol y sin ningún flag especial. Para tener el primer administrador: que esa persona se registre con su correo real, y que quien administre la base de datos le asigne el rol `AdminAutoDiscoveryIAM` directamente en la base (ejemplo para SQL Server):

````code-block
```sql
INSERT INTO UserRoles (UserId, RoleId, AssignedAt, PublicId, CreatedAt, IsDeleted)
SELECT u.Id, r.Id, SYSUTCDATETIME(), NEWID(), SYSUTCDATETIME(), 0
FROM Users u CROSS JOIN Roles r
WHERE u.Email = 'tu-correo-real@ejemplo.com' AND r.Name = 'AdminAutoDiscoveryIAM';
```
````

`PublicId`, `AssignedAt`, `CreatedAt` e `IsDeleted` son obligatorios: un `INSERT` solo con `UserId`/`RoleId` falla.

A partir de ahí, esa cuenta administra a todos los demás usuarios desde la API.

**`IsSuAdmin` e `IsDevelopment` solo se marcan a mano, directamente en la base de datos**, y solo los marca quien la administra. Es deliberado: ninguna llamada a la API, cuenta comprometida o rol mal configurado puede otorgarlos. Dale `IsDevelopment` solo a quien vaya a correr `POST /permissions/sync`:

````code-block
```sql
UPDATE Users SET IsDevelopment = 1 WHERE Email = 'quien-sincroniza@ejemplo.com';
UPDATE Users SET IsSuAdmin = 1 WHERE Email = 'tu-correo-real@ejemplo.com';
```
````

---

## Regla de no escalada

Nadie otorga ni administra permisos que no tiene. Al guardar, la librería revisa que quien hace la operación tenga:

- **Al asignar o restaurar un rol a un usuario** (o reactivar un rol): todos los permisos de ese rol.
- **Al asignar o restaurar un permiso a un rol**: ese permiso.
- **Al cambiar el email de otro usuario**: todos los permisos de ese usuario, y que ese usuario no tenga flags. Sin esto, quien solo puede editar usuarios le cambiaría el email a un administrador y tomaría su cuenta con el restablecimiento de contraseña.

Si falta algo, la API responde 403 y no guarda nada. La regla aplica en cualquier camino (asignación individual, restauración u operación masiva), así que no depende de cómo se arme cada rol.

No aplica a cuentas con `IsAdmin`, `IsSuAdmin` o `IsDevelopment`, ni a quien tiene **todos** los permisos administrativos de la librería (el rol `AdminAutoDiscoveryIAM` completo): ese ya administra todo, y es quien otorga los permisos de tus propios endpoints después de cada sincronización, que al principio no tiene nadie. Lo que la regla restringe son los roles administrativos parciales. Por ejemplo, un rol de soporte que solo puede asignar roles no puede asignarse a sí mismo `AdminAutoDiscoveryIAM`.

## Permisos para tus propios endpoints

El secure-by-default también aplica a **tus** endpoints, así que cada uno necesita un `Permission`. La librería lo deriva del namespace de la clase que declara el handler del endpoint y lo crea cuando sincronizas.

### Convención de namespaces

`<CualquierRaíz>.Features.<Feature>.[Commands|Queries.]<Acción>` produce la clave `feature.accion_snake_case`. La raíz es libre, y la acción es siempre el **último** segmento, así que un slice anidado es un permiso propio:

| Namespace de la clase que declara el handler | Clave del permiso |
|---|---|
| `MiApi.Features.Pedidos.Commands.CrearPedido` | `pedidos.crear_pedido` |
| `Empresa.Tienda.Features.Pedidos.Queries.GetPedidos` | `pedidos.get_pedidos` |
| `MiApi.Features.Pedidos.Commands.CrearPedido.Borrador` | `pedidos.borrador` |
| `MiApi.Pedidos.Endpoints` (sin segmento `Features`) | ninguna: el sync la reporta, ver abajo |

Varias rutas mapeadas desde el mismo namespace comparten un solo permiso (un slice, grano grueso). Con una lambda en línea, cuenta la clase que contiene el `app.MapPost(...)`; con un method group (`app.MapPost("/pedidos", PedidoHandlers.Crear)`), cuenta la clase de ese método.

### Sincroniza después de cada despliegue

Cada vez que agregues o renombres endpoints, crea sus permisos con `POST /permissions/sync`. Solo puede llamarlo un usuario con `IsDevelopment == true`:

````code-block
```bash
curl -X POST https://tu-api/permissions/sync \
  -H "Authorization: Bearer <token de un usuario IsDevelopment>" \
  -H "Content-Type: application/json" \
  -d '{ "forceFullSync": false, "dryRun": false }'
```
````

- Mientras no se sincronice, un endpoint nuevo responde 403 a todos, salvo a los usuarios con `IsAdmin`/`IsDevelopment`/`IsSuAdmin`.
- Los permisos nuevos no pertenecen a ningún rol. Asígnalos con `PUT /roles/{rolePublicId}/permissions/{permissionPublicId}`, y el rol a los usuarios con `PUT /users/{userPublicId}/roles/{rolePublicId}`. `GET /permissions` lista los permisos con su `publicId`.
- Renombrar un slice cambia su clave: el permiso anterior se marca como obsoleto (nunca se borra) y se crea uno nuevo, que hay que volver a asignar.
- Con `"dryRun": true` ves qué cambiaría sin escribir nada.

### Sincroniza desde código, sin login HTTP

En un pipeline de despliegue no hace falta un usuario `IsDevelopment` ni levantar el servidor. `app.SyncAutoDiscoveryIAMPermissionsAsync()` hace la misma sincronización desde `Program.cs`. Va **después** de `app.MapAutoDiscoveryIAMEndpoints()` y de mapear tus propios endpoints: el sync lee la tabla de rutas, y lo que todavía no está mapeado no existe para él. Un patrón común es una bandera de arranque que sincroniza y termina:

````code-block
```csharp
app.MapAutoDiscoveryIAMEndpoints();
app.MapPedidosEndpoints(); // tus endpoints

await app.SeedAutoDiscoveryIAMDefaultDataAsync();

if (args.Contains("--sync-permissions", StringComparer.Ordinal))
{
  var sync = await app.SyncAutoDiscoveryIAMPermissionsAsync();
  Console.WriteLine($"{sync.OrchestrationResult.PermissionsCreated} permisos nuevos");
  return;
}

app.Run();
```
````

- En el despliegue: `dotnet MiApi.dll --sync-permissions` después de aplicar las migraciones, y luego arranca la app normal.
- Acepta las mismas opciones que el endpoint: `app.SyncAutoDiscoveryIAMPermissionsAsync(new SyncPermissionsRequestDto(DryRun: true))`.
- Devuelve el mismo resultado que el endpoint (permisos nuevos, actualizados, obsoletos y `EndpointsWithoutPermission`).
- Si se llama antes de mapear los endpoints, o si el sync falla (por ejemplo, una clave duplicada), lanza `InvalidOperationException`: el proceso termina con error y el pipeline se detiene.
- No resuelvas `SyncPermissionsHandler` a mano antes de `app.Run()`: hasta que la app arranca, ASP.NET Core no conecta las rutas mapeadas a su `EndpointDataSource`, y el sync no encontraría ningún endpoint. La extensión lee las rutas directo de la app.
- El SampleHost del repositorio trae la bandera `--sync-permissions` como ejemplo.
- No agrega ninguna ruta HTTP: solo lo corre quien ejecuta el proceso de la app, y la bandera sale de sus argumentos de línea de comandos, nunca de una petición. Por HTTP, el único camino sigue siendo `POST /permissions/sync`, que exige `IsDevelopment`. Tampoco otorga permisos: solo crea, actualiza y marca obsoletos.

### Qué reporta y qué rechaza el sync

- **`endpointsWithoutPermission`** en la respuesta lista los endpoints que exigen un permiso pero cuyo namespace no sigue la convención. Muévelos bajo `Features`, o márcalos con `[PermissionsNotRequired]`, `[RequiresDevelopmentAccess]` o `[RequiresSuAdminAccess]` si no deben depender de un rol.
- **Una clave duplicada hace fallar el sync con un 400** que nombra los dos namespaces. Pasa cuando dos slices distintos producen la misma clave, por ejemplo tu `MiApi.Features.Users.Commands.CreateUser` contra el `users.create_user` de la propia librería. Renombra tu feature o tu acción: si no, quien tuviera uno de los dos permisos entraría también al otro sin que nadie lo decida.

## Verificación step-up con el Authenticator

Para una acción sensible de tu app (firmar, borrar algo importante, cambiar datos de pago), puedes pedirle al usuario que ya inició sesión un código de su app autenticadora. `ITwoFactorStepUpService` lo verifica con las mismas protecciones que el segundo factor del login:

- Un código ya usado, o uno anterior, no vuelve a servir: el paso de tiempo aceptado queda guardado en la base.
- Cada código incorrecto cuenta para el bloqueo de la cuenta, con el mismo contador y los mismos `Lockout:MaxFailedAttempts`/`LockoutMinutes` del login. Al llegar al máximo, la cuenta queda bloqueada también para iniciar sesión.
- Quien tenga una sesión robada puede fallar códigos a propósito para bloquear al dueño: es la misma exposición que ya tiene el login con contraseña. El bloqueo no cierra las sesiones abiertas y vence solo al terminar `LockoutMinutes`. Antes de eso, el dueño lo quita restableciendo su contraseña (ver «Si alguien roba una sesión», más abajo), o un administrador lo quita sin tocar la contraseña ni las sesiones (ver «Desbloquear una cuenta», más abajo).

La librería no expone un endpoint para esto: la verificación solo vale dentro del endpoint que hace la acción. Inyecta el servicio en el tuyo:

````code-block
```csharp
app.MapPost("/pedidos/{id}/cancelar", async (
  Guid id,
  CancelarPedidoRequest request,
  ITwoFactorStepUpService stepUp,
  HttpContext context,
  CancellationToken cancellationToken) =>
{
  var result = await stepUp.VerifyCurrentUserAsync(
    request.Codigo,
    context.Connection.RemoteIpAddress?.ToString(),
    cancellationToken);

  return result.Status switch
  {
    TwoFactorStepUpStatus.Verified => Results.Ok(/* cancela el pedido */),
    TwoFactorStepUpStatus.LockedOut => Results.StatusCode(StatusCodes.Status423Locked),
    TwoFactorStepUpStatus.NotEnrolled => Results.Problem("Activa el Authenticator para esta operación.", statusCode: StatusCodes.Status403Forbidden),
    _ => Results.Unauthorized(),
  };
});
```
````

- `VerifyCurrentUserAsync` usa el usuario del JWT de la petición; `VerifyAsync(userPublicId, ...)` recibe el `PublicId` explícito.
- Resultados: `Verified`, `InvalidCode` (incorrecto, vencido o ya usado), `LockedOut` (con `LockoutEnd`), `NotEnrolled` (el usuario no tiene el Authenticator activo) y `UserNotFound` (sin sesión, o usuario inexistente o inactivo).
- Solo aplica al método Authenticator. El enrolamiento sigue siendo `POST /users/me/2fa/authenticator/enroll`, que devuelve el secreto en Base32 y la URI `otpauth://` con el `TwoFactor:Issuer` de tu configuración. La librería nunca genera la imagen del QR: tu cliente la dibuja con la librería que elijas.
- Agrega una regla de `RateLimiting` para tu endpoint (por ejemplo `post:/pedidos/*/cancelar`, 10 por minuto), igual que las rutas de 2FA de la librería.

## Desbloquear una cuenta

`POST /users/{publicId}/unlock` (permiso `users.unlock_user`, incluido en el rol `AdminAutoDiscoveryIAM`) quita el bloqueo por intentos fallidos sin esperar a que venza `Lockout:LockoutMinutes`:

- Limpia el bloqueo y pone en cero el contador de intentos fallidos.
- No cambia la contraseña ni cierra las sesiones abiertas: sirve cuando el dueño no tiene su correo a la mano o cuando otra persona falló intentos con su usuario. Si la sesión pudo ser robada, el camino es el restablecimiento de contraseña de la sección siguiente, que sí cierra las sesiones.
- Registra el evento de seguridad `AccountUnlocked`, con el `PublicId` de quien desbloqueó, la IP y si había un bloqueo vigente.
- Sobre una cuenta sin bloqueo responde 200 igual (solo pone en cero los intentos que tuviera). Una cuenta con flags solo la desbloquea quien tiene un nivel igual o superior; si no, responde 403.

## Desactivar y reactivar una cuenta

Para quitarle el acceso a alguien que se va (fin de contrato, baja) sin borrar la cuenta, y conservar su historial y su auditoría, usa `POST /users/{publicId}/deactivate` (permiso `users.deactivate_user`). Para devolvérselo, `POST /users/{publicId}/reactivate` (permiso `users.reactivate_user`). Los dos permisos vienen en el rol `AdminAutoDiscoveryIAM`, y son distintos de los de aprobar o rechazar registros: puedes delegar una cosa sin la otra.

Al desactivar:

- La cuenta queda inactiva (`IsActive = false`, estado `inactive`) y no puede iniciar sesión, ni con contraseña ni con un proveedor externo.
- Se cierran todas sus sesiones: los refresh tokens se revocan y los access tokens ya emitidos dejan de valer en la siguiente petición, en todos los endpoints.
- La cuenta, sus roles, su contraseña y sus datos se conservan tal cual.
- Se registra el evento de seguridad `AccountDeactivated`, con el `PublicId` de quien la desactivó y la IP.

Al reactivar, la cuenta vuelve a quedar activa con lo que tenía y se registra `AccountReactivated`. Las sesiones de antes no reviven, aunque sus tokens no hayan vencido: la persona inicia sesión de nuevo. No se mandan correos y no se quita un bloqueo por intentos fallidos (para eso está el desbloqueo de la sección anterior).

Las reglas:

- Las dos operaciones responden 200 si la cuenta ya estaba en el estado pedido.
- Una cuenta que todavía no confirma su correo o espera aprobación responde 409: esas se rechazan con `POST /users/{publicId}/reject` o se activan con `POST /users/{publicId}/approve`. Así, desactivar y reactivar nunca se salta la confirmación ni la aprobación.
- Nadie puede desactivar su propia cuenta (409); para eliminarla está `DELETE /users/me`.
- Una cuenta con flags solo la desactiva o reactiva quien tiene un nivel igual o superior; si no, responde 403.

## Si alguien roba una sesión

El camino del dueño es "olvidé mi contraseña" (`POST /users/password/reset/request` y `POST /users/password/reset/confirm`). Al confirmar la contraseña nueva:

- Se revocan todos los refresh tokens del usuario: ninguna sesión abierta puede renovarse.
- Los access tokens ya emitidos dejan de valer en la siguiente petición (`TokenValidFrom`), sin esperar a que expiren.
- Se quita el bloqueo por intentos fallidos y el correo queda confirmado.

El reenvío de activación por un administrador (`POST /users/{publicId}/activation/resend`) no es el camino para una cuenta robada: solo aplica a cuentas inactivas, y una cuenta robada sigue activa. Tampoco puede quien robó la sesión cambiar el correo de la cuenta a escondidas: el cambio de correo pasa por la revisión de un administrador y lo ejecuta un `IsSuAdmin`.
