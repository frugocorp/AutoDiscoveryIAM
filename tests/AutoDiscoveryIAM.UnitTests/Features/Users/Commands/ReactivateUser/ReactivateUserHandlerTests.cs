using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common.Security.SecurityEvents;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data.UoW;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Services.AuthContext;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Infrastructure.Logging;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Catalogs;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Entities;
using NSubstitute;
using Xunit;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.UnitTests.Features.Users.Commands.ReactivateUser;

public class ReactivateUserHandlerTests
{
  private readonly IReactivateUserRepository _repository = Substitute.For<IReactivateUserRepository>();
  private readonly ISecurityEventLogger _securityEventLogger = Substitute.For<ISecurityEventLogger>();
  private readonly IAutoDiscoveryIAMUnitOfWork _unitOfWork = Substitute.For<IAutoDiscoveryIAMUnitOfWork>();
  private readonly IAuthContextService _authContextService = Substitute.For<IAuthContextService>();

  private ReactivateUserHandler CreateHandler()
    => new(_repository, Substitute.For<IUserLogger>(), _securityEventLogger, _unitOfWork, _authContextService);

  private User CreateUser(bool isActive, string status)
  {
    var user = new User
    {
      PublicId = Guid.NewGuid(),
      Username = "regresa",
      Email = "regresa@test.local",
      IsActive = isActive,
      Status = status,
    };
    _repository.GetByPublicIdAsync(user.PublicId, Arg.Any<CancellationToken>()).Returns(user);
    return user;
  }

  [Fact(DisplayName = "Cuenta inexistente responde 404 y no guarda")]
  public async Task Handle_UserNotFound_Returns404()
  {
    var publicId = Guid.NewGuid();
    _repository.GetByPublicIdAsync(publicId, Arg.Any<CancellationToken>()).Returns((User?)null);

    var result = await CreateHandler().Handle(new ReactivateUserCommand(publicId, "10.0.0.1"), CancellationToken.None);

    result.Success.Should().BeFalse();
    result.ErrorInfo.Should().Be(ErrorInfo.Status404NotFound);
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
  }

  [Theory(DisplayName = "Cuenta inactiva: la deja activa, guarda y registra el evento")]
  [InlineData(UserStatusCatalog.Inactive)]
  [InlineData(UserStatusCatalog.Suspended)]
  [InlineData(UserStatusCatalog.Blocked)]
  public async Task Handle_InactiveUser_Reactivates(string status)
  {
    var user = CreateUser(isActive: false, status);
    var callerPublicId = Guid.NewGuid();
    _authContextService.GetCurrentUserPublicId().Returns(callerPublicId);

    var result = await CreateHandler().Handle(new ReactivateUserCommand(user.PublicId, "10.0.0.1"), CancellationToken.None);

    result.Success.Should().BeTrue();
    result.Data!.WasInactive.Should().BeTrue();
    result.Data.Status.Should().Be(UserStatusCatalog.Active);
    user.IsActive.Should().BeTrue();
    user.Status.Should().Be(UserStatusCatalog.Active);
    await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    _securityEventLogger.Received(1).LogSecurityEvent(
      SecurityEventType.AccountReactivated,
      user.Email,
      "10.0.0.1",
      Arg.Any<string?>(),
      Arg.Is<string?>(d => d != null && d.Contains(callerPublicId.ToString(), StringComparison.Ordinal)));
  }

  [Fact(DisplayName = "Cuenta ya activa: responde 200 sin guardar")]
  public async Task Handle_ActiveUser_IsIdempotent()
  {
    var user = CreateUser(isActive: true, UserStatusCatalog.Active);

    var result = await CreateHandler().Handle(new ReactivateUserCommand(user.PublicId, null), CancellationToken.None);

    result.Success.Should().BeTrue();
    result.Data!.WasInactive.Should().BeFalse();
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
  }

  [Theory(DisplayName = "Cuenta pendiente de confirmar o de aprobación: responde 409 y no la activa")]
  [InlineData(UserStatusCatalog.Pending)]
  [InlineData(UserStatusCatalog.PendingApproval)]
  public async Task Handle_PendingUser_Returns409(string status)
  {
    var user = CreateUser(isActive: false, status);

    var result = await CreateHandler().Handle(new ReactivateUserCommand(user.PublicId, null), CancellationToken.None);

    result.Success.Should().BeFalse();
    result.ErrorInfo.Should().Be(ErrorInfo.Status422Business);
    result.Error.Should().Be(ReactivateUserHandler.PendingAccountMessage);
    user.IsActive.Should().BeFalse();
    user.Status.Should().Be(status);
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
  }

  [Fact(DisplayName = "Cuenta con flags y llamador sin nivel: responde 403 y no la activa")]
  public async Task Handle_FlaggedTargetWithoutLevel_Returns403()
  {
    var user = CreateUser(isActive: false, UserStatusCatalog.Inactive);
    user.IsAdmin = true;
    _authContextService.GetCurrentUserAsync().Returns(new User { Username = "soporte", Email = "soporte@test.local" });

    var result = await CreateHandler().Handle(new ReactivateUserCommand(user.PublicId, null), CancellationToken.None);

    result.Success.Should().BeFalse();
    result.ErrorInfo.Should().Be(ErrorInfo.Status403Forbidden);
    user.IsActive.Should().BeFalse();
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
  }
}
