// -----------------------------------------------------------------------
// <copyright file="UnlockUserDI.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.UnlockUser;

public static class UnlockUserDI
{
  public static IServiceCollection AddUnlockUserDI(this IServiceCollection services)
  {
    services.AddScoped<IUnlockUserRepository, UnlockUserRepository>();
    services.AddScoped<UnlockUserHandler>();
    return services;
  }
}
