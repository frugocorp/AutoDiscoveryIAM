// -----------------------------------------------------------------------
// <copyright file="UnlockUserCommand.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.UnlockUser;

/// <summary>
/// Comando para quitar el bloqueo por intentos fallidos de una cuenta.
/// </summary>
/// <param name="PublicId">PublicId de la cuenta a desbloquear.</param>
/// <param name="IpAddress">IP del administrador que desbloquea, para el evento de seguridad.</param>
public record UnlockUserCommand(Guid PublicId, string? IpAddress);
