// -----------------------------------------------------------------------
// <copyright file="DeactivateUserDI.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.DeactivateUser;

public static class DeactivateUserDI
{
  public static IServiceCollection AddDeactivateUserDI(this IServiceCollection services)
  {
    services.AddScoped<IDeactivateUserRepository, DeactivateUserRepository>();
    services.AddScoped<DeactivateUserHandler>();
    return services;
  }
}
