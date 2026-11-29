// -----------------------------------------------------------------------
// <copyright file="DeactivateUserHandler.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.Security.SecurityEvents;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data.UoW;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Commands.RefreshToken;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Services.AuthContext;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Infrastructure.Authorization;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Infrastructure.Logging;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Catalogs;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Entities;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser;

/// <summary>
/// Quita el acceso a una cuenta sin borrarla: la deja inactiva, cierra todas sus sesiones y deja un
/// evento de seguridad con quién la desactivó. La cuenta, sus roles y su historial se conservan, y
/// <c>POST /users/{publicId}/reactivate</c> le devuelve el acceso.
/// </summary>
/// <param name="repository">Acceso a datos de la desactivación.</param>
/// <param name="refreshTokenRepository">Revoca los refresh tokens de la cuenta.</param>
/// <param name="logger">Logger de la feature de usuarios.</param>
/// <param name="securityEventLogger">Registro de eventos de seguridad.</param>
/// <param name="unitOfWork">Unidad de trabajo para guardar el cambio.</param>
/// <param name="authContextService">Usuario de la petición, para la jerarquía de niveles (<see cref="UserAccessHierarchy"/>).</param>
/// <remarks>
/// Es idempotente: sobre una cuenta ya inactiva responde 200 y vuelve a cerrar sus sesiones. Una
/// cuenta pendiente de confirmar su correo o de aprobación no se desactiva aquí (409): esas se
/// rechazan con <c>POST /users/{publicId}/reject</c>, para que reactivarla después no se salte la
/// confirmación ni la aprobación. Nadie se desactiva a sí mismo (409): para eso está
/// <c>DELETE /users/me</c>.
/// </remarks>
public class DeactivateUserHandler(
  IDeactivateUserRepository repository,
  IRefreshTokenRepository refreshTokenRepository,
  IUserLogger logger,
  ISecurityEventLogger securityEventLogger,
  IAutoDiscoveryIAMUnitOfWork unitOfWork,
  IAuthContextService authContextService)
{
  /// <summary>Mensaje cuando la cuenta todavía está pendiente de confirmar su correo o de aprobación.</summary>
  public const string PendingAccountMessage = "La cuenta está pendiente de confirmar su correo o de aprobación: recházala con POST /users/{publicId}/reject.";

  /// <summary>Mensaje cuando quien llama intenta desactivar su propia cuenta.</summary>
  public const string SelfDeactivationMessage = "No puedes desactivar tu propia cuenta; para eliminarla usa DELETE /users/me.";

  private readonly IDeactivateUserRepository _repository = repository;
  private readonly IRefreshTokenRepository _refreshTokenRepository = refreshTokenRepository;
  private readonly IUserLogger _logger = logger;
  private readonly ISecurityEventLogger _securityEventLogger = securityEventLogger;
  private readonly IAutoDiscoveryIAMUnitOfWork _unitOfWork = unitOfWork;
  private readonly IAuthContextService _authContextService = authContextService;

  /// <summary>
  /// Desactiva la cuenta indicada.
  /// </summary>
  /// <param name="command">Cuenta a desactivar e IP de quien lo pide.</param>
  /// <param name="cancellationToken">Token de cancelación.</param>
  /// <returns>Datos de la cuenta desactivada, o el error 404, 403 o 409.</returns>
  public async Task<OperationResult<DeactivateUserResponseDto>> Handle(DeactivateUserCommand command, CancellationToken cancellationToken)
  {
    ArgumentNullException.ThrowIfNull(command);

    var user = await _repository.GetByPublicIdAsync(command.PublicId, cancellationToken);
    if (user == null)
    {
      _logger.LogUserNotFoundByPublicId(command.PublicId);
      return OperationResult.Fail<DeactivateUserResponseDto>(ErrorInfo.Status404NotFound, "Usuario no encontrado.");
    }

    var callerPublicId = _authContextService.GetCurrentUserPublicId();
    var rejection = await ValidateAsync(user, callerPublicId);
    if (rejection != null)
    {
      return rejection;
    }

    var wasActive = user.IsActive;

    user.IsActive = false;
    user.Status = UserStatusCatalog.Inactive;

    // Cierra todas las sesiones. Mientras la cuenta está inactiva la validación del JWT ya rechaza sus
    // tokens; mover TokenValidFrom hace que los emitidos antes de este momento sigan sin valer después
    // de reactivarla, y revocar los refresh tokens impide renovarlos.
    user.TokenValidFrom = TimeHelpers.GetCurrentMexicoTime();
    await _refreshTokenRepository.RevokeUserTokensAsync(user.Id, "account_deactivated", cancellationToken);

    await _unitOfWork.SaveChangesAsync(cancellationToken);

    _securityEventLogger.LogSecurityEvent(
      SecurityEventType.AccountDeactivated,
      user.Email,
      command.IpAddress,
      $"/users/{user.PublicId}/deactivate",
      $"Cuenta desactivada por {callerPublicId?.ToString() ?? "desconocido"}. Estaba activa: {(wasActive ? "sí" : "no")}.");
    _logger.LogUserUpdatedSuccessfully(user.PublicId, "Cuenta desactivada por un administrador");

    return OperationResult.Ok(new DeactivateUserResponseDto(
      user.PublicId,
      user.Username,
      user.Email,
      wasActive,
      user.Status));
  }

  /// <summary>
  /// Revisa que quien llama pueda desactivar la cuenta: nivel suficiente, que no sea la suya y que no
  /// esté pendiente de confirmar su correo o de aprobación.
  /// </summary>
  /// <param name="user">Cuenta a desactivar.</param>
  /// <param name="callerPublicId">PublicId de quien llama.</param>
  /// <returns>El error 403 o 409, o <c>null</c> si se puede desactivar.</returns>
  private async Task<OperationResult<DeactivateUserResponseDto>?> ValidateAsync(User user, Guid? callerPublicId)
  {
    // Un administrador por rol no desactiva una cuenta de nivel superior (ver UserAccessHierarchy).
    if (!await UserAccessHierarchy.CanManageAsync(_authContextService, user))
    {
      return OperationResult.Fail<DeactivateUserResponseDto>(ErrorInfo.Status403Forbidden, UserAccessHierarchy.InsufficientLevelMessage);
    }

    if (callerPublicId == user.PublicId)
    {
      return OperationResult.Fail<DeactivateUserResponseDto>(ErrorInfo.Status422Business, SelfDeactivationMessage);
    }

    if (user.Status is UserStatusCatalog.Pending or UserStatusCatalog.PendingApproval)
    {
      return OperationResult.Fail<DeactivateUserResponseDto>(ErrorInfo.Status422Business, PendingAccountMessage);
    }

    return null;
  }
}
