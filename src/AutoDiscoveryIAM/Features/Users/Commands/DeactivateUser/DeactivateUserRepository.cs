// -----------------------------------------------------------------------
// <copyright file="DeactivateUserRepository.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser;

/// <summary>
/// Acceso a datos de la desactivación de cuentas.
/// </summary>
public interface IDeactivateUserRepository
{
  /// <summary>
  /// Obtiene la cuenta por su identificador público, excluyendo las eliminadas lógicamente.
  /// </summary>
  /// <param name="publicId">Identificador público de la cuenta.</param>
  /// <param name="cancellationToken">Token de cancelación.</param>
  /// <returns>La cuenta, o <c>null</c> si no existe.</returns>
  Task<User?> GetByPublicIdAsync(Guid publicId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Implementación de <see cref="IDeactivateUserRepository"/> con Entity Framework.
/// </summary>
/// <param name="context">Contexto de base de datos.</param>
public class DeactivateUserRepository(AutoDiscoveryIAMDbContext context) : IDeactivateUserRepository
{
  private readonly AutoDiscoveryIAMDbContext _context = context;

  /// <inheritdoc />
  public Task<User?> GetByPublicIdAsync(Guid publicId, CancellationToken cancellationToken = default)
    => _context.Users.FirstOrDefaultAsync(u => u.PublicId == publicId && !u.IsDeleted, cancellationToken);
}
