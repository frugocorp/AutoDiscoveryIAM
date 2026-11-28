// -----------------------------------------------------------------------
// <copyright file="UnlockUserResponseDto.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.UnlockUser;

/// <summary>
/// Resultado del desbloqueo de una cuenta.
/// </summary>
/// <param name="PublicId">Identificador público de la cuenta.</param>
/// <param name="Username">Nombre de usuario.</param>
/// <param name="Email">Correo de la cuenta.</param>
/// <param name="WasLockedOut">Si la cuenta tenía un bloqueo vigente antes de desbloquearla.</param>
/// <param name="ClearedFailedAttempts">Intentos fallidos que llevaba la cuenta y que se pusieron en cero.</param>
public record UnlockUserResponseDto(
    Guid PublicId,
    string Username,
    string Email,
    bool WasLockedOut,
    int ClearedFailedAttempts);
