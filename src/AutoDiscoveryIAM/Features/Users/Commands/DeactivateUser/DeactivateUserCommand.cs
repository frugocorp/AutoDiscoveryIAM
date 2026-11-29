// -----------------------------------------------------------------------
// <copyright file="DeactivateUserCommand.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser;

/// <summary>
/// Comando para quitarle el acceso a una cuenta sin borrarla.
/// </summary>
/// <param name="PublicId">PublicId de la cuenta a desactivar.</param>
/// <param name="IpAddress">IP del administrador que desactiva, para el evento de seguridad.</param>
public record DeactivateUserCommand(Guid PublicId, string? IpAddress);
