// -----------------------------------------------------------------------
// <copyright file="DeactivateUserResponse.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.ApiResponse;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser;

/// <summary>
/// Respuesta de <c>POST /users/{publicId}/deactivate</c>.
/// </summary>
public record DeactivateUserResponse : ApiResponse<DeactivateUserResponseDto>
{
  /// <summary>
  /// Inicializa una nueva instancia de <see cref="DeactivateUserResponse"/>.
  /// </summary>
  /// <param name="success">Indica si la desactivación fue exitosa.</param>
  /// <param name="data">Datos de la cuenta desactivada, o <c>null</c> si falló.</param>
  /// <param name="error">Mensaje de error, o <c>null</c> si la operación fue exitosa.</param>
  /// <param name="errorInfo">Metadatos estructurados del error, o <c>null</c> si la operación fue exitosa.</param>
  public DeactivateUserResponse(
      bool success,
      DeactivateUserResponseDto? data,
      string? error = null,
      ErrorInfo? errorInfo = null)
      : base(success, data, error, errorInfo)
  {
  }
}
