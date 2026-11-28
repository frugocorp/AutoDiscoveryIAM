// -----------------------------------------------------------------------
// <copyright file="UnlockUserHandler.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.Security.SecurityEvents;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data.UoW;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Services.AuthContext;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Infrastructure.Authorization;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Infrastructure.Logging;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.UnlockUser;

/// <summary>
/// Quita el bloqueo por intentos fallidos de una cuenta: limpia <c>LockoutEnd</c> y pone
/// <c>FailedLoginAttempts</c> en cero. No cambia la contraseña ni cierra las sesiones abiertas, y
/// deja un evento de seguridad con quién desbloqueó.
/// </summary>
/// <param name="repository">Acceso a datos del desbloqueo.</param>
/// <param name="logger">Logger de la feature de usuarios.</param>
/// <param name="securityEventLogger">Registro de eventos de seguridad.</param>
/// <param name="unitOfWork">Unidad de trabajo para guardar el cambio.</param>
/// <param name="authContextService">Usuario de la petición, para la jerarquía de niveles (<see cref="UserAccessHierarchy"/>).</param>
/// <remarks>
/// Es idempotente: sobre una cuenta sin bloqueo responde 200 y solo pone en cero los intentos
/// fallidos que tuviera. Una cuenta con flags solo la desbloquea quien tiene un nivel igual o
/// superior, la misma regla que aprobar o rechazar una cuenta.
/// </remarks>
public class UnlockUserHandler(
  IUnlockUserRepository repository,
  IUserLogger logger,
  ISecurityEventLogger securityEventLogger,
  IAutoDiscoveryIAMUnitOfWork unitOfWork,
  IAuthContextService authContextService)
{
  private readonly IUnlockUserRepository _repository = repository;
  private readonly IUserLogger _logger = logger;
  private readonly ISecurityEventLogger _securityEventLogger = securityEventLogger;
  private readonly IAutoDiscoveryIAMUnitOfWork _unitOfWork = unitOfWork;
  private readonly IAuthContextService _authContextService = authContextService;

  /// <summary>
  /// Desbloquea la cuenta indicada.
  /// </summary>
  /// <param name="command">Cuenta a desbloquear e IP de quien lo pide.</param>
  /// <param name="cancellationToken">Token de cancelación.</param>
  /// <returns>Datos de la cuenta desbloqueada, o el error 404 o 403.</returns>
  public async Task<OperationResult<UnlockUserResponseDto>> Handle(UnlockUserCommand command, CancellationToken cancellationToken)
  {
    ArgumentNullException.ThrowIfNull(command);

    var user = await _repository.GetByPublicIdAsync(command.PublicId, cancellationToken);
    if (user == null)
    {
      _logger.LogUserNotFoundByPublicId(command.PublicId);
      return OperationResult.Fail<UnlockUserResponseDto>(ErrorInfo.Status404NotFound, "Usuario no encontrado.");
    }

    // Un administrador por rol no desbloquea una cuenta de nivel superior (ver UserAccessHierarchy).
    if (!await UserAccessHierarchy.CanManageAsync(_authContextService, user))
    {
      return OperationResult.Fail<UnlockUserResponseDto>(ErrorInfo.Status403Forbidden, UserAccessHierarchy.InsufficientLevelMessage);
    }

    var wasLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd.Value > TimeHelpers.GetCurrentMexicoTime();
    var clearedFailedAttempts = user.FailedLoginAttempts;

    user.LockoutEnd = null;
    user.FailedLoginAttempts = 0;

    await _unitOfWork.SaveChangesAsync(cancellationToken);

    var unlockedBy = _authContextService.GetCurrentUserPublicId()?.ToString() ?? "desconocido";
    _securityEventLogger.LogSecurityEvent(
      SecurityEventType.AccountUnlocked,
      user.Email,
      command.IpAddress,
      $"/users/{user.PublicId}/unlock",
      $"Cuenta desbloqueada por {unlockedBy}. Bloqueo vigente: {(wasLockedOut ? "sí" : "no")}; intentos fallidos puestos en cero: {clearedFailedAttempts}.");
    _logger.LogUserUpdatedSuccessfully(user.PublicId, "Cuenta desbloqueada por un administrador");

    return OperationResult.Ok(new UnlockUserResponseDto(
      user.PublicId,
      user.Username,
      user.Email,
      wasLockedOut,
      clearedFailedAttempts));
  }
}
