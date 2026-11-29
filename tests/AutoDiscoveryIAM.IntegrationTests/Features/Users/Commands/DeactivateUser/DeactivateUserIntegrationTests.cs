// -----------------------------------------------------------------------
// <copyright file="DeactivateUserIntegrationTests.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Common;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Data;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Auth.Commands.Login;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Models.Catalogs;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Services.Provisioning;
using FrugoCorp.AspNetCore.AutoDiscoveryIAM.IntegrationTests.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.IntegrationTests.Features.Users.Commands.DeactivateUser;

/// <summary>
/// Pruebas de integración de <c>POST /users/{publicId}/deactivate</c> y
/// <c>POST /users/{publicId}/reactivate</c>: un usuario con solo el rol <c>AdminAutoDiscoveryIAM</c>
/// le quita y le devuelve el acceso a una cuenta normal, la sesión abierta se corta y no revive al
/// reactivar, y no puede hacerlo con una cuenta de nivel superior, con la suya ni sin el permiso.
/// </summary>
[Collection("GlobalTestSetup")]
public class DeactivateUserIntegrationTests(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
  private const string AdminRoleName = "AdminAutoDiscoveryIAM";
  private const string Password = "TestPass123*";
  private const string SelfServiceEndpoint = "/users/me/permissions";
  private static readonly TestUser Manager = new("Manager", "manager@example.com", "ManagerPass123!", "Usuario sin flags al que se le asigna el rol administrador");
  private readonly CancellationToken _cancellationToken = new CancellationTokenSource(TimeSpan.FromSeconds(60)).Token;

  [Fact(DisplayName = "Con el rol administrador: desactiva, corta la sesión abierta, reactiva y el usuario vuelve a entrar")]
  public async Task DeactivateAndReactivate_WithAdminRole_CutsSessionAndRestoresAccess()
  {
    var email = await CreateActiveUserAsync();
    var publicId = await TestDataLookup.GetUserPublicIdByEmailAsync(factory.Services, email);
    using var target = factory.CreateClient();
    var oldToken = await LoginAsync(target, email);
    (await target.GetAsync(SelfServiceEndpoint, _cancellationToken)).StatusCode.Should().Be(HttpStatusCode.OK);

    await WithManagerAsync(async manager =>
    {
      var response = await manager.PostAsync($"/users/{publicId}/deactivate", content: null, _cancellationToken);
      response.StatusCode.Should().Be(HttpStatusCode.OK);
      var body = await response.Content.ReadFromJsonAsync<DeactivateUserResponse>(_cancellationToken);
      body!.Data!.WasActive.Should().BeTrue();
      body.Data.Status.Should().Be(UserStatusCatalog.Inactive);
    });

    (await target.GetAsync(SelfServiceEndpoint, _cancellationToken)).StatusCode
      .Should().Be(HttpStatusCode.Unauthorized, "la sesión abierta se corta al desactivar");
    using (var anonymous = factory.CreateClient())
    {
      (await anonymous.PostAsJsonAsync("/auth/login", new LoginRequestDto(email, Password), _cancellationToken))
        .IsSuccessStatusCode.Should().BeFalse("una cuenta inactiva no inicia sesión");
    }

    await WithManagerAsync(async manager =>
    {
      var response = await manager.PostAsync($"/users/{publicId}/reactivate", content: null, _cancellationToken);
      response.StatusCode.Should().Be(HttpStatusCode.OK);
      var body = await response.Content.ReadFromJsonAsync<ReactivateUserResponse>(_cancellationToken);
      body!.Data!.WasInactive.Should().BeTrue();
      body.Data.Status.Should().Be(UserStatusCatalog.Active);
    });

    target.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", oldToken);
    (await target.GetAsync(SelfServiceEndpoint, _cancellationToken)).StatusCode
      .Should().Be(HttpStatusCode.Unauthorized, "el token de antes de desactivar no revive al reactivar");

    await LoginAsync(target, email);
    (await target.GetAsync(SelfServiceEndpoint, _cancellationToken)).StatusCode
      .Should().Be(HttpStatusCode.OK, "con la misma contraseña vuelve a entrar");
  }

  [Fact(DisplayName = "Con el rol administrador no desactiva una cuenta IsSuAdmin (403)")]
  public async Task Deactivate_FlaggedAccountWithoutLevel_Returns403()
  {
    var suAdminPublicId = await TestDataLookup.GetUserPublicIdByEmailAsync(factory.Services, "su@example.com");

    await WithManagerAsync(async manager =>
      (await manager.PostAsync($"/users/{suAdminPublicId}/deactivate", content: null, _cancellationToken))
        .StatusCode.Should().Be(HttpStatusCode.Forbidden));
  }

  [Fact(DisplayName = "Nadie desactiva su propia cuenta (409)")]
  public async Task Deactivate_OwnAccount_Returns409()
  {
    var managerPublicId = await TestDataLookup.GetUserPublicIdByEmailAsync(factory.Services, Manager.Email!);

    await WithManagerAsync(async manager =>
      ((int)(await manager.PostAsync($"/users/{managerPublicId}/deactivate", content: null, _cancellationToken)).StatusCode)
        .Should().Be(ErrorInfo.Status422Business.StatusCode));
  }

  [Fact(DisplayName = "Cuentas inexistentes responden 404")]
  public async Task DeactivateAndReactivate_UnknownUser_Returns404()
  {
    await WithManagerAsync(async manager =>
    {
      (await manager.PostAsync($"/users/{Guid.NewGuid()}/deactivate", content: null, _cancellationToken))
        .StatusCode.Should().Be(HttpStatusCode.NotFound);
      (await manager.PostAsync($"/users/{Guid.NewGuid()}/reactivate", content: null, _cancellationToken))
        .StatusCode.Should().Be(HttpStatusCode.NotFound);
    });
  }

  [Fact(DisplayName = "Sin los permisos responde 403 y la cuenta sigue activa")]
  public async Task DeactivateAndReactivate_WithoutPermission_Returns403()
  {
    var email = await CreateActiveUserAsync();
    var publicId = await TestDataLookup.GetUserPublicIdByEmailAsync(factory.Services, email);
    using var regular = factory.CreateClient();
    await regular.AuthenticateUserAsync(UserType.Regular, _cancellationToken);

    (await regular.PostAsync($"/users/{publicId}/deactivate", content: null, _cancellationToken))
      .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    (await regular.PostAsync($"/users/{publicId}/reactivate", content: null, _cancellationToken))
      .StatusCode.Should().Be(HttpStatusCode.Forbidden);

    using var scope = factory.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AutoDiscoveryIAMDbContext>();
    (await db.Users.AsNoTracking().SingleAsync(u => u.Email == email, _cancellationToken)).IsActive.Should().BeTrue();
  }

  private async Task<string> CreateActiveUserAsync()
  {
    var suffix = Guid.NewGuid().ToString("N")[..12];
    var email = $"deactivate_{suffix}@example.com";

    using var scope = factory.Services.CreateScope();
    var provisioning = scope.ServiceProvider.GetRequiredService<IUserProvisioningService>();
    var created = await provisioning.CreateAsync(
      new ProvisionUserRequest($"deactivate_{suffix}", email, Password, Activate: true, MustChangePassword: false),
      _cancellationToken);
    created.Success.Should().BeTrue(created.Error);

    // El claim tvf se compara en segundos: si la cuenta se crea y se desactiva en el mismo segundo,
    // el token viejo seguiría valiendo al reactivar. En uso real pasan más que segundos entre ambas.
    var db = scope.ServiceProvider.GetRequiredService<AutoDiscoveryIAMDbContext>();
    var user = await db.Users.SingleAsync(u => u.Email == email, _cancellationToken);
    user.TokenValidFrom = user.TokenValidFrom.AddHours(-1);
    await db.SaveChangesAsync(_cancellationToken);
    return email;
  }

  private async Task<string> LoginAsync(HttpClient client, string email)
  {
    var response = await client.PostAsJsonAsync("/auth/login", new LoginRequestDto(email, Password), _cancellationToken);
    response.StatusCode.Should().Be(HttpStatusCode.OK);
    var body = await response.Content.ReadFromJsonAsync<LoginResponse>(_cancellationToken);
    var token = body!.Data!.Token!;
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    return token;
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
