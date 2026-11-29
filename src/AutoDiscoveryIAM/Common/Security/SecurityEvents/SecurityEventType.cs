namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.Security.SecurityEvents;

/// <summary>
/// Catálogo cerrado de eventos de seguridad que se registran de forma centralizada,
/// filtrable por tipo independientemente de la feature que lo dispare.
/// </summary>
public enum SecurityEventType
{
  LoginFailed,
  AccountLockedOut,
  TwoFactorFailed,
  RefreshTokenReuseDetected,
  PermissionDenied,
  AccessTokenRejectedBlacklisted,

  /// <summary>Un administrador quitó el bloqueo por intentos fallidos de una cuenta.</summary>
  AccountUnlocked,

  /// <summary>Un administrador le quitó el acceso a una cuenta sin borrarla.</summary>
  AccountDeactivated,

  /// <summary>Un administrador le devolvió el acceso a una cuenta desactivada.</summary>
  AccountReactivated,
}
