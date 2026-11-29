// -----------------------------------------------------------------------
// <copyright file="ReactivateUserEndPoint.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.ApiResponse;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser.Docs;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Infrastructure.Middleware.Authorization;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser;

public static class ReactivateUserEndPoint
{
  public static void MapReactivateUserEndpoint(this IEndpointRouteBuilder app)
  {
    app.MapPost("/users/{publicId:guid}/reactivate", async (
        Guid publicId,
        HttpContext context,
        ReactivateUserHandler handler,
        CancellationToken cancellationToken) =>
    {
      var command = new ReactivateUserCommand(publicId, context.Connection.RemoteIpAddress?.ToString());
      var result = await handler.Handle(command, cancellationToken);

      if (result.Success)
      {
        return Results.Ok(new ReactivateUserResponse(true, result.Data));
      }

      return Results.Json(
        new ReactivateUserResponse(false, null, result.Error, result.ErrorInfo),
        statusCode: result.ErrorInfo?.StatusCode ?? StatusCodes.Status500InternalServerError);
    })
    .RequireAuthorization()
    .WithName("ReactivateUser")
    .WithTags("Users")
    .WithSummary("Devuelve el acceso a una cuenta desactivada (administrativo).")
    .WithDescription("Deja la cuenta activa (IsActive = true, estado active) con los mismos roles, contraseña y datos que tenía. Las sesiones cerradas al desactivarla no vuelven: la persona inicia sesión de nuevo. No quita el bloqueo por intentos fallidos ni manda correos. Registra un evento de seguridad AccountReactivated con quién la reactivó. Sobre una cuenta ya activa responde 200 igual. Una cuenta pendiente de confirmar su correo o de aprobación responde 409 (se activa con POST /users/{publicId}/approve). Requiere el permiso RBAC del endpoint; una cuenta con flags solo la reactiva quien tiene un nivel igual o superior.")
    .Produces<ReactivateUserResponse>(StatusCodes.Status200OK, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status401Unauthorized.StatusCode, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status403Forbidden.StatusCode, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status404NotFound.StatusCode, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status422Business.StatusCode, "application/json")
    .WithMetadata(
        new RequirePermissionsAttribute("Reactivación de cuentas por un administrador."),
        new ReactivateUserOperationDocs());
  }
}
