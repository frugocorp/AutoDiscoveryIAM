// -----------------------------------------------------------------------
// <copyright file="DeactivateUserResponseDto.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser;

/// <summary>
/// Resultado de la desactivación de una cuenta.
/// </summary>
/// <param name="PublicId">Identificador público de la cuenta.</param>
/// <param name="Username">Nombre de usuario.</param>
/// <param name="Email">Correo de la cuenta.</param>
/// <param name="WasActive">Si la cuenta estaba activa antes de desactivarla.</param>
/// <param name="Status">Estado de la cuenta después de la operación.</param>
public record DeactivateUserResponseDto(
    Guid PublicId,
    string Username,
    string Email,
    bool WasActive,
    string Status);
