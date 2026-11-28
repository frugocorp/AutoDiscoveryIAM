using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.Security.SecurityEvents;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data.UoW;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Services.AuthContext;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.UnlockUser;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Infrastructure.Logging;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Entities;
using NSubstitute;
using Xunit;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.UnitTests.Features.Users.Commands.UnlockUser;

public class UnlockUserHandlerTests
{
  private readonly IUnlockUserRepository _repository = Substitute.For<IUnlockUserRepository>();
  private readonly ISecurityEventLogger _securityEventLogger = Substitute.For<ISecurityEventLogger>();
  private readonly IAutoDiscoveryIAMUnitOfWork _unitOfWork = Substitute.For<IAutoDiscoveryIAMUnitOfWork>();
  private readonly IAuthContextService _authContextService = Substitute.For<IAuthContextService>();

  private UnlockUserHandler CreateHandler()
    => new(_repository, Substitute.For<IUserLogger>(), _securityEventLogger, _unitOfWork, _authContextService);

  private static User CreateUser(DateTime? lockoutEnd, int failedAttempts) => new()
  {
    PublicId = Guid.NewGuid(),
    Username = "bloqueado",
    Email = "bloqueado@test.local",
    LockoutEnd = lockoutEnd,
    FailedLoginAttempts = failedAttempts,
  };

  [Fact(DisplayName = "Cuenta inexistente responde 404 y no guarda")]
  public async Task Handle_UserNotFound_Returns404()
  {
    var publicId = Guid.NewGuid();
    _repository.GetByPublicIdAsync(publicId, Arg.Any<CancellationToken>()).Returns((User?)null);

    var result = await CreateHandler().Handle(new UnlockUserCommand(publicId, "10.0.0.1"), CancellationToken.None);

    result.Success.Should().BeFalse();
    result.ErrorInfo.Should().Be(ErrorInfo.Status404NotFound);
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
  }

  [Fact(DisplayName = "Cuenta bloqueada: limpia el bloqueo y los intentos, guarda y registra el evento")]
  public async Task Handle_LockedUser_ClearsLockoutAndLogsEvent()
  {
    var user = CreateUser(TimeHelpers.GetCurrentMexicoTime().AddMinutes(30), 5);
    var callerPublicId = Guid.NewGuid();
    _repository.GetByPublicIdAsync(user.PublicId, Arg.Any<CancellationToken>()).Returns(user);
    _authContextService.GetCurrentUserPublicId().Returns(callerPublicId);

    var result = await CreateHandler().Handle(new UnlockUserCommand(user.PublicId, "10.0.0.1"), CancellationToken.None);

    result.Success.Should().BeTrue();
    result.Data!.WasLockedOut.Should().BeTrue();
    result.Data.ClearedFailedAttempts.Should().Be(5);
    user.LockoutEnd.Should().BeNull();
    user.FailedLoginAttempts.Should().Be(0);
    await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    _securityEventLogger.Received(1).LogSecurityEvent(
      SecurityEventType.AccountUnlocked,
      user.Email,
      "10.0.0.1",
      Arg.Any<string?>(),
      Arg.Is<string?>(d => d != null && d.Contains(callerPublicId.ToString(), StringComparison.Ordinal)));
  }

  [Fact(DisplayName = "Cuenta sin bloqueo vigente: responde 200 e informa que no estaba bloqueada")]
  public async Task Handle_NotLockedUser_IsIdempotent()
  {
    var user = CreateUser(TimeHelpers.GetCurrentMexicoTime().AddMinutes(-5), 2);
    _repository.GetByPublicIdAsync(user.PublicId, Arg.Any<CancellationToken>()).Returns(user);

    var result = await CreateHandler().Handle(new UnlockUserCommand(user.PublicId, null), CancellationToken.None);

    result.Success.Should().BeTrue();
    result.Data!.WasLockedOut.Should().BeFalse();
    result.Data.ClearedFailedAttempts.Should().Be(2);
    user.LockoutEnd.Should().BeNull();
    user.FailedLoginAttempts.Should().Be(0);
  }

  [Fact(DisplayName = "Cuenta con flags y llamador sin nivel: responde 403 y no toca la cuenta")]
  public async Task Handle_FlaggedTargetWithoutLevel_Returns403()
  {
    var lockoutEnd = TimeHelpers.GetCurrentMexicoTime().AddMinutes(30);
    var user = CreateUser(lockoutEnd, 5);
    user.IsSuAdmin = true;
    _repository.GetByPublicIdAsync(user.PublicId, Arg.Any<CancellationToken>()).Returns(user);
    _authContextService.GetCurrentUserAsync().Returns(new User { Username = "soporte", Email = "soporte@test.local" });

    var result = await CreateHandler().Handle(new UnlockUserCommand(user.PublicId, null), CancellationToken.None);

    result.Success.Should().BeFalse();
    result.ErrorInfo.Should().Be(ErrorInfo.Status403Forbidden);
    user.LockoutEnd.Should().Be(lockoutEnd);
    user.FailedLoginAttempts.Should().Be(5);
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    _securityEventLogger.DidNotReceive().LogSecurityEvent(
      Arg.Any<SecurityEventType>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>());
  }
}
