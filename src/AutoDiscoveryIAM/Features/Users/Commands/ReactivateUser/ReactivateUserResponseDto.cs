// -----------------------------------------------------------------------
// <copyright file="ReactivateUserResponseDto.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser;

/// <summary>
/// Resultado de la reactivación de una cuenta.
/// </summary>
/// <param name="PublicId">Identificador público de la cuenta.</param>
/// <param name="Username">Nombre de usuario.</param>
/// <param name="Email">Correo de la cuenta.</param>
/// <param name="WasInactive">Si la cuenta estaba inactiva antes de reactivarla.</param>
/// <param name="Status">Estado de la cuenta después de la operación.</param>
public record ReactivateUserResponseDto(
    Guid PublicId,
    string Username,
    string Email,
    bool WasInactive,
    string Status);
