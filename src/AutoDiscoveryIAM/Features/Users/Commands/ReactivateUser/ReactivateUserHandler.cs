// -----------------------------------------------------------------------
// <copyright file="ReactivateUserHandler.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.Security.SecurityEvents;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data.UoW;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Services.AuthContext;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Infrastructure.Authorization;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Infrastructure.Logging;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Catalogs;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser;

/// <summary>
/// Devuelve el acceso a una cuenta desactivada: la deja activa con los mismos roles, contraseña y
/// datos que tenía, y deja un evento de seguridad con quién la reactivó. Las sesiones cerradas al
/// desactivarla no vuelven: la persona inicia sesión de nuevo.
/// </summary>
/// <param name="repository">Acceso a datos de la reactivación.</param>
/// <param name="logger">Logger de la feature de usuarios.</param>
/// <param name="securityEventLogger">Registro de eventos de seguridad.</param>
/// <param name="unitOfWork">Unidad de trabajo para guardar el cambio.</param>
/// <param name="authContextService">Usuario de la petición, para la jerarquía de niveles (<see cref="UserAccessHierarchy"/>).</param>
/// <remarks>
/// Es idempotente: sobre una cuenta ya activa responde 200 sin cambiar nada. Una cuenta pendiente de
/// confirmar su correo o de aprobación no se reactiva aquí (409): se activa con
/// <c>POST /users/{publicId}/approve</c>, para no saltarse esos pasos sin querer. No toca el bloqueo
/// por intentos fallidos (para eso está <c>POST /users/{publicId}/unlock</c>) ni manda correos.
/// </remarks>
public class ReactivateUserHandler(
  IReactivateUserRepository repository,
  IUserLogger logger,
  ISecurityEventLogger securityEventLogger,
  IAutoDiscoveryIAMUnitOfWork unitOfWork,
  IAuthContextService authContextService)
{
  /// <summary>Mensaje cuando la cuenta todavía está pendiente de confirmar su correo o de aprobación.</summary>
  public const string PendingAccountMessage = "La cuenta está pendiente de confirmar su correo o de aprobación: actívala con POST /users/{publicId}/approve.";

  private readonly IReactivateUserRepository _repository = repository;
  private readonly IUserLogger _logger = logger;
  private readonly ISecurityEventLogger _securityEventLogger = securityEventLogger;
  private readonly IAutoDiscoveryIAMUnitOfWork _unitOfWork = unitOfWork;
  private readonly IAuthContextService _authContextService = authContextService;

  /// <summary>
  /// Reactiva la cuenta indicada.
  /// </summary>
  /// <param name="command">Cuenta a reactivar e IP de quien lo pide.</param>
  /// <param name="cancellationToken">Token de cancelación.</param>
  /// <returns>Datos de la cuenta reactivada, o el error 404, 403 o 409.</returns>
  public async Task<OperationResult<ReactivateUserResponseDto>> Handle(ReactivateUserCommand command, CancellationToken cancellationToken)
  {
    ArgumentNullException.ThrowIfNull(command);

    var user = await _repository.GetByPublicIdAsync(command.PublicId, cancellationToken);
    if (user == null)
    {
      _logger.LogUserNotFoundByPublicId(command.PublicId);
      return OperationResult.Fail<ReactivateUserResponseDto>(ErrorInfo.Status404NotFound, "Usuario no encontrado.");
    }

    // Un administrador por rol no reactiva una cuenta de nivel superior (ver UserAccessHierarchy).
    if (!await UserAccessHierarchy.CanManageAsync(_authContextService, user))
    {
      return OperationResult.Fail<ReactivateUserResponseDto>(ErrorInfo.Status403Forbidden, UserAccessHierarchy.InsufficientLevelMessage);
    }

    if (user.Status is UserStatusCatalog.Pending or UserStatusCatalog.PendingApproval)
    {
      return OperationResult.Fail<ReactivateUserResponseDto>(ErrorInfo.Status422Business, PendingAccountMessage);
    }

    var wasInactive = !user.IsActive || user.Status != UserStatusCatalog.Active;
    if (wasInactive)
    {
      user.IsActive = true;
      user.Status = UserStatusCatalog.Active;
      await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    var reactivatedBy = _authContextService.GetCurrentUserPublicId()?.ToString() ?? "desconocido";
    _securityEventLogger.LogSecurityEvent(
      SecurityEventType.AccountReactivated,
      user.Email,
      command.IpAddress,
      $"/users/{user.PublicId}/reactivate",
      $"Cuenta reactivada por {reactivatedBy}. Estaba inactiva: {(wasInactive ? "sí" : "no")}.");
    _logger.LogUserUpdatedSuccessfully(user.PublicId, "Cuenta reactivada por un administrador");

    return OperationResult.Ok(new ReactivateUserResponseDto(
      user.PublicId,
      user.Username,
      user.Email,
      wasInactive,
      user.Status));
  }
}
