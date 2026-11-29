// -----------------------------------------------------------------------
// <copyright file="ReactivateUserCommand.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser;

/// <summary>
/// Comando para devolverle el acceso a una cuenta desactivada.
/// </summary>
/// <param name="PublicId">PublicId de la cuenta a reactivar.</param>
/// <param name="IpAddress">IP del administrador que reactiva, para el evento de seguridad.</param>
public record ReactivateUserCommand(Guid PublicId, string? IpAddress);
