// -----------------------------------------------------------------------
// <copyright file="ReactivateUserRepository.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser;

/// <summary>
/// Acceso a datos de la reactivación de cuentas.
/// </summary>
public interface IReactivateUserRepository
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
/// Implementación de <see cref="IReactivateUserRepository"/> con Entity Framework.
/// </summary>
/// <param name="context">Contexto de base de datos.</param>
public class ReactivateUserRepository(AutoDiscoveryIAMDbContext context) : IReactivateUserRepository
{
  private readonly AutoDiscoveryIAMDbContext _context = context;

  /// <inheritdoc />
  public Task<User?> GetByPublicIdAsync(Guid publicId, CancellationToken cancellationToken = default)
    => _context.Users.FirstOrDefaultAsync(u => u.PublicId == publicId && !u.IsDeleted, cancellationToken);
}
