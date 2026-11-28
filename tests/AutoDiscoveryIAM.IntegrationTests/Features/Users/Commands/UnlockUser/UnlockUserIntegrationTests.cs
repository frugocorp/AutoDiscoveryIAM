// -----------------------------------------------------------------------
// <copyright file="UnlockUserIntegrationTests.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Commands.Login;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.UnlockUser;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Services.Provisioning;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.IntegrationTests.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.IntegrationTests.Features.Users.Commands.UnlockUser;

/// <summary>
/// Pruebas de integración de <c>POST /users/{publicId}/unlock</c>: un usuario con solo el rol
/// <c>AdminAutoDiscoveryIAM</c> desbloquea una cuenta normal, pero no una de nivel superior, y quien
/// no tiene el permiso recibe 403.
/// </summary>
[Collection("GlobalTestSetup")]
public class UnlockUserIntegrationTests(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
  private const string AdminRoleName = "AdminAutoDiscoveryIAM";
  private const string Password = "TestPass123*";
  private static readonly TestUser Manager = new("Manager", "manager@example.com", "ManagerPass123!", "Usuario sin flags al que se le asigna el rol administrador");
  private readonly CancellationToken _cancellationToken = new CancellationTokenSource(TimeSpan.FromSeconds(60)).Token;

  [Fact(DisplayName = "Con el rol administrador: desbloquea la cuenta, conserva la contraseña y el usuario vuelve a entrar")]
  public async Task Unlock_WithAdminRole_ClearsLockoutAndAllowsLogin()
  {
    var email = await CreateLockedUserAsync();
    var publicId = await TestDataLookup.GetUserPublicIdByEmailAsync(factory.Services, email);
    using var client = factory.CreateClient();

    (await client.PostAsJsonAsync("/auth/login", new LoginRequestDto(email, Password), _cancellationToken))
      .IsSuccessStatusCode.Should().BeFalse("la cuenta empieza bloqueada");

    await WithManagerAsync(async manager =>
    {
      var response = await manager.PostAsync($"/users/{publicId}/unlock", content: null, _cancellationToken);

      response.StatusCode.Should().Be(HttpStatusCode.OK);
      var body = await response.Content.ReadFromJsonAsync<UnlockUserResponse>(_cancellationToken);
      body!.Data!.WasLockedOut.Should().BeTrue();
      body.Data.ClearedFailedAttempts.Should().Be(5);
    });

    using (var scope = factory.Services.CreateScope())
    {
      var db = scope.ServiceProvider.GetRequiredService<AutoDiscoveryIAMDbContext>();
      var user = await db.Users.AsNoTracking().SingleAsync(u => u.Email == email, _cancellationToken);
      user.LockoutEnd.Should().BeNull();
      user.FailedLoginAttempts.Should().Be(0);
    }

    (await client.PostAsJsonAsync("/auth/login", new LoginRequestDto(email, Password), _cancellationToken))
      .StatusCode.Should().Be(HttpStatusCode.OK, "la contraseña no cambia al desbloquear");
  }

  [Fact(DisplayName = "Con el rol administrador no desbloquea una cuenta IsSuAdmin (403)")]
  public async Task Unlock_FlaggedAccountWithoutLevel_Returns403()
  {
    var suAdminPublicId = await TestDataLookup.GetUserPublicIdByEmailAsync(factory.Services, "su@example.com");

    await WithManagerAsync(async manager =>
      (await manager.PostAsync($"/users/{suAdminPublicId}/unlock", content: null, _cancellationToken))
        .StatusCode.Should().Be(HttpStatusCode.Forbidden));
  }

  [Fact(DisplayName = "Cuenta inexistente responde 404")]
  public async Task Unlock_UnknownUser_Returns404()
  {
    await WithManagerAsync(async manager =>
      (await manager.PostAsync($"/users/{Guid.NewGuid()}/unlock", content: null, _cancellationToken))
        .StatusCode.Should().Be(HttpStatusCode.NotFound));
  }

  [Fact(DisplayName = "Sin el permiso users.unlock_user responde 403 y la cuenta sigue bloqueada")]
  public async Task Unlock_WithoutPermission_Returns403()
  {
    var email = await CreateLockedUserAsync();
    var publicId = await TestDataLookup.GetUserPublicIdByEmailAsync(factory.Services, email);
    using var regular = factory.CreateClient();
    await regular.AuthenticateUserAsync(UserType.Regular, _cancellationToken);

    (await regular.PostAsync($"/users/{publicId}/unlock", content: null, _cancellationToken))
      .StatusCode.Should().Be(HttpStatusCode.Forbidden);

    using var scope = factory.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AutoDiscoveryIAMDbContext>();
    (await db.Users.AsNoTracking().SingleAsync(u => u.Email == email, _cancellationToken)).LockoutEnd.Should().NotBeNull();
  }

  private async Task<string> CreateLockedUserAsync()
  {
    var suffix = Guid.NewGuid().ToString("N")[..12];
    var email = $"unlock_{suffix}@example.com";

    using var scope = factory.Services.CreateScope();
    var provisioning = scope.ServiceProvider.GetRequiredService<IUserProvisioningService>();
    var created = await provisioning.CreateAsync(
      new ProvisionUserRequest($"unlock_{suffix}", email, Password, Activate: true, MustChangePassword: false),
      _cancellationToken);
    created.Success.Should().BeTrue(created.Error);

    var db = scope.ServiceProvider.GetRequiredService<AutoDiscoveryIAMDbContext>();
    var user = await db.Users.SingleAsync(u => u.Email == email, _cancellationToken);
    user.LockoutEnd = TimeHelpers.GetCurrentMexicoTime().AddMinutes(30);
    user.FailedLoginAttempts = 5;
    await db.SaveChangesAsync(_cancellationToken);
    return email;
  }

  private async Task WithManagerAsync(Func<HttpClient, Task> act)
  {
    using var suAdmin = factory.CreateClient();
    await suAdmin.AuthenticateUserAsync(UserType.SuAdmin, _cancellationToken);
    var rolePublicId = await TestDataLookup.GetRolePublicIdByNameAsync(factory.Services, AdminRoleName);
    var managerPublicId = await TestDataLookup.GetUserPublicIdByEmailAsync(factory.Services, Manager.Email!);
    (await suAdmin.PutAsync($"/users/{managerPublicId}/roles/{rolePublicId}", content: null, _cancellationToken))
      .StatusCode.Should().Be(HttpStatusCode.OK);

    try
    {
      using var manager = factory.CreateClient();
      await manager.AuthenticateUserAsync(Manager, _cancellationToken);
      await act(manager);
    }
    finally
    {
      await suAdmin.DeleteAsync($"/users/{managerPublicId}/roles/{rolePublicId}", _cancellationToken);
    }
  }
}
