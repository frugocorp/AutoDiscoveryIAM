using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.Security.SecurityEvents;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data.UoW;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Commands.RefreshToken;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Services.AuthContext;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Infrastructure.Logging;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Catalogs;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Entities;
using NSubstitute;
using Xunit;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.UnitTests.Features.Users.Commands.DeactivateUser;

public class DeactivateUserHandlerTests
{
  private readonly IDeactivateUserRepository _repository = Substitute.For<IDeactivateUserRepository>();
  private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
  private readonly ISecurityEventLogger _securityEventLogger = Substitute.For<ISecurityEventLogger>();
  private readonly IAutoDiscoveryIAMUnitOfWork _unitOfWork = Substitute.For<IAutoDiscoveryIAMUnitOfWork>();
  private readonly IAuthContextService _authContextService = Substitute.For<IAuthContextService>();

  private DeactivateUserHandler CreateHandler()
    => new(_repository, _refreshTokenRepository, Substitute.For<IUserLogger>(), _securityEventLogger, _unitOfWork, _authContextService);

  private User CreateUser(bool isActive, string status)
  {
    var user = new User
    {
      Id = 42,
      PublicId = Guid.NewGuid(),
      Username = "saliente",
      Email = "saliente@test.local",
      IsActive = isActive,
      Status = status,
      TokenValidFrom = TimeHelpers.GetCurrentMexicoTime().AddDays(-1),
    };
    _repository.GetByPublicIdAsync(user.PublicId, Arg.Any<CancellationToken>()).Returns(user);
    return user;
  }

  [Fact(DisplayName = "Cuenta inexistente responde 404 y no guarda")]
  public async Task Handle_UserNotFound_Returns404()
  {
    var publicId = Guid.NewGuid();
    _repository.GetByPublicIdAsync(publicId, Arg.Any<CancellationToken>()).Returns((User?)null);

    var result = await CreateHandler().Handle(new DeactivateUserCommand(publicId, "10.0.0.1"), CancellationToken.None);

    result.Success.Should().BeFalse();
    result.ErrorInfo.Should().Be(ErrorInfo.Status404NotFound);
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
  }

  [Fact(DisplayName = "Cuenta activa: la deja inactiva, cierra sus sesiones, guarda y registra el evento")]
  public async Task Handle_ActiveUser_DeactivatesAndRevokesSessions()
  {
    var user = CreateUser(isActive: true, UserStatusCatalog.Active);
    var previousTokenValidFrom = user.TokenValidFrom;
    var callerPublicId = Guid.NewGuid();
    _authContextService.GetCurrentUserPublicId().Returns(callerPublicId);

    var result = await CreateHandler().Handle(new DeactivateUserCommand(user.PublicId, "10.0.0.1"), CancellationToken.None);

    result.Success.Should().BeTrue();
    result.Data!.WasActive.Should().BeTrue();
    result.Data.Status.Should().Be(UserStatusCatalog.Inactive);
    user.IsActive.Should().BeFalse();
    user.Status.Should().Be(UserStatusCatalog.Inactive);
    user.TokenValidFrom.Should().BeAfter(previousTokenValidFrom);
    await _refreshTokenRepository.Received(1).RevokeUserTokensAsync(user.Id, "account_deactivated", Arg.Any<CancellationToken>());
    await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    _securityEventLogger.Received(1).LogSecurityEvent(
      SecurityEventType.AccountDeactivated,
      user.Email,
      "10.0.0.1",
      Arg.Any<string?>(),
      Arg.Is<string?>(d => d != null && d.Contains(callerPublicId.ToString(), StringComparison.Ordinal)));
  }

  [Fact(DisplayName = "Cuenta ya inactiva: responde 200 e informa que no estaba activa")]
  public async Task Handle_InactiveUser_IsIdempotent()
  {
    var user = CreateUser(isActive: false, UserStatusCatalog.Inactive);

    var result = await CreateHandler().Handle(new DeactivateUserCommand(user.PublicId, null), CancellationToken.None);

    result.Success.Should().BeTrue();
    result.Data!.WasActive.Should().BeFalse();
    user.IsActive.Should().BeFalse();
  }

  [Theory(DisplayName = "Cuenta pendiente de confirmar o de aprobación: responde 409 y no la toca")]
  [InlineData(UserStatusCatalog.Pending)]
  [InlineData(UserStatusCatalog.PendingApproval)]
  public async Task Handle_PendingUser_Returns409(string status)
  {
    var user = CreateUser(isActive: false, status);

    var result = await CreateHandler().Handle(new DeactivateUserCommand(user.PublicId, null), CancellationToken.None);

    result.Success.Should().BeFalse();
    result.ErrorInfo.Should().Be(ErrorInfo.Status422Business);
    result.Error.Should().Be(DeactivateUserHandler.PendingAccountMessage);
    user.Status.Should().Be(status);
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
  }

  [Fact(DisplayName = "Quien llama no puede desactivar su propia cuenta (409)")]
  public async Task Handle_SelfDeactivation_Returns409()
  {
    var user = CreateUser(isActive: true, UserStatusCatalog.Active);
    _authContextService.GetCurrentUserPublicId().Returns(user.PublicId);

    var result = await CreateHandler().Handle(new DeactivateUserCommand(user.PublicId, null), CancellationToken.None);

    result.Success.Should().BeFalse();
    result.ErrorInfo.Should().Be(ErrorInfo.Status422Business);
    result.Error.Should().Be(DeactivateUserHandler.SelfDeactivationMessage);
    user.IsActive.Should().BeTrue();
    await _refreshTokenRepository.DidNotReceive().RevokeUserTokensAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact(DisplayName = "Cuenta con flags y llamador sin nivel: responde 403 y no toca la cuenta")]
  public async Task Handle_FlaggedTargetWithoutLevel_Returns403()
  {
    var user = CreateUser(isActive: true, UserStatusCatalog.Active);
    user.IsSuAdmin = true;
    _authContextService.GetCurrentUserAsync().Returns(new User { Username = "soporte", Email = "soporte@test.local" });

    var result = await CreateHandler().Handle(new DeactivateUserCommand(user.PublicId, null), CancellationToken.None);

    result.Success.Should().BeFalse();
    result.ErrorInfo.Should().Be(ErrorInfo.Status403Forbidden);
    user.IsActive.Should().BeTrue();
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    _securityEventLogger.DidNotReceive().LogSecurityEvent(
      Arg.Any<SecurityEventType>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>());
  }
}
