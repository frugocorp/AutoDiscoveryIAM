// -----------------------------------------------------------------------
// <copyright file="UnlockUserResponse.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.ApiResponse;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.UnlockUser;

/// <summary>
/// Respuesta de <c>POST /users/{publicId}/unlock</c>.
/// </summary>
public record UnlockUserResponse : ApiResponse<UnlockUserResponseDto>
{
  /// <summary>
  /// Inicializa una nueva instancia de <see cref="UnlockUserResponse"/>.
  /// </summary>
  /// <param name="success">Indica si el desbloqueo fue exitoso.</param>
  /// <param name="data">Datos de la cuenta desbloqueada, o <c>null</c> si falló.</param>
  /// <param name="error">Mensaje de error, o <c>null</c> si la operación fue exitosa.</param>
  /// <param name="errorInfo">Metadatos estructurados del error, o <c>null</c> si la operación fue exitosa.</param>
  public UnlockUserResponse(
      bool success,
      UnlockUserResponseDto? data,
      string? error = null,
      ErrorInfo? errorInfo = null)
      : base(success, data, error, errorInfo)
  {
  }
}
