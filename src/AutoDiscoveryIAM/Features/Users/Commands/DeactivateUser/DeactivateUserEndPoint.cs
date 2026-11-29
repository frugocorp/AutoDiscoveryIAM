// -----------------------------------------------------------------------
// <copyright file="DeactivateUserEndPoint.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.ApiResponse;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser.Docs;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Infrastructure.Middleware.Authorization;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser;

public static class DeactivateUserEndPoint
{
  public static void MapDeactivateUserEndpoint(this IEndpointRouteBuilder app)
  {
    app.MapPost("/users/{publicId:guid}/deactivate", async (
        Guid publicId,
        HttpContext context,
        DeactivateUserHandler handler,
        CancellationToken cancellationToken) =>
    {
      var command = new DeactivateUserCommand(publicId, context.Connection.RemoteIpAddress?.ToString());
      var result = await handler.Handle(command, cancellationToken);

      if (result.Success)
      {
        return Results.Ok(new DeactivateUserResponse(true, result.Data));
      }

      return Results.Json(
        new DeactivateUserResponse(false, null, result.Error, result.ErrorInfo),
        statusCode: result.ErrorInfo?.StatusCode ?? StatusCodes.Status500InternalServerError);
    })
    .RequireAuthorization()
    .WithName("DeactivateUser")
    .WithTags("Users")
    .WithSummary("Quita el acceso a una cuenta sin borrarla (administrativo).")
    .WithDescription("Deja la cuenta inactiva (IsActive = false, estado inactive) y cierra todas sus sesiones: los access tokens ya emitidos dejan de valer y los refresh tokens se revocan. La cuenta, sus roles y su historial se conservan; POST /users/{publicId}/reactivate le devuelve el acceso. Registra un evento de seguridad AccountDeactivated con quién la desactivó. Sobre una cuenta ya inactiva responde 200 igual. Una cuenta pendiente de confirmar su correo o de aprobación responde 409 (se rechaza con POST /users/{publicId}/reject), y nadie puede desactivar su propia cuenta (409). Requiere el permiso RBAC del endpoint; una cuenta con flags solo la desactiva quien tiene un nivel igual o superior.")
    .Produces<DeactivateUserResponse>(StatusCodes.Status200OK, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status401Unauthorized.StatusCode, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status403Forbidden.StatusCode, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status404NotFound.StatusCode, "application/json")
    .Produces<ApiResponse<object>>(ErrorInfo.Status422Business.StatusCode, "application/json")
    .WithMetadata(
        new RequirePermissionsAttribute("Desactivación de cuentas por un administrador."),
        new DeactivateUserOperationDocs());
  }
}
