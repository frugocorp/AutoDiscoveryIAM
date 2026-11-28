// -----------------------------------------------------------------------
// <copyright file="UnlockUserEndPoint.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.ApiResponse;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.UnlockUser.Docs;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Infrastructure.Middleware.Authorization;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.UnlockUser;

public static class UnlockUserEndPoint
{
  public static void MapUnlockUserEndpoint(this IEndpointRouteBuilder app)
  {
    app.MapPost("/users/{publicId:guid}/unlock", async (
        Guid publicId,
        HttpContext context,
        UnlockUserHandler handler,
        CancellationToken cancellationToken) =>
    {
      var command = new UnlockUserCommand(publicId, context.Connection.RemoteIpAddress?.ToString());
      var result = await handler.Handle(command, cancellationToken);

      if (result.Success)
      {
        return Results.Ok(new UnlockUserResponse(true, result.Data));
      }

      return Results.Json(
        new UnlockUserResponse(false, null, result.Error, result.ErrorInfo),
        statusCode: result.ErrorInfo?.StatusCode ?? StatusCodes.Status500InternalServerError);
    })
    .RequireAuthorization()
    .WithName("UnlockUser")
    .WithTags("Users")
    .WithSummary("Quita el bloqueo por intentos fallidos de una cuenta (administrativo).")
    .WithDescription("Limpia el bloqueo (LockoutEnd) y pone en cero los intentos fallidos. No cambia la contraseña ni cierra las sesiones abiertas, y registra un evento de seguridad AccountUnlocked con quién desbloqueó. Sobre una cuenta sin bloqueo responde 200 igual. Requiere el permiso RBAC del endpoint; una cuenta con flags solo la desbloquea quien tiene un nivel igual o superior.")
    .Produces<UnlockUserResponse>(StatusCodes.Status200OK, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status401Unauthorized.StatusCode, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status403Forbidden.StatusCode, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status404NotFound.StatusCode, "application/json")
    .WithMetadata(
        new RequirePermissionsAttribute("Desbloqueo de cuentas por un administrador."),
        new UnlockUserOperationDocs());
  }
}
