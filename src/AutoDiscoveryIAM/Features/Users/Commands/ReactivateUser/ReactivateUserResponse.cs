// -----------------------------------------------------------------------
// <copyright file="ReactivateUserResponse.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.ApiResponse;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser;

/// <summary>
/// Respuesta de <c>POST /users/{publicId}/reactivate</c>.
/// </summary>
public record ReactivateUserResponse : ApiResponse<ReactivateUserResponseDto>
{
  /// <summary>
  /// Inicializa una nueva instancia de <see cref="ReactivateUserResponse"/>.
  /// </summary>
  /// <param name="success">Indica si la reactivación fue exitosa.</param>
  /// <param name="data">Datos de la cuenta reactivada, o <c>null</c> si falló.</param>
  /// <param name="error">Mensaje de error, o <c>null</c> si la operación fue exitosa.</param>
  /// <param name="errorInfo">Metadatos estructurados del error, o <c>null</c> si la operación fue exitosa.</param>
  public ReactivateUserResponse(
      bool success,
      ReactivateUserResponseDto? data,
      string? error = null,
      ErrorInfo? errorInfo = null)
      : base(success, data, error, errorInfo)
  {
  }
}
