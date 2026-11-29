// -----------------------------------------------------------------------
// <copyright file="ReactivateUserDI.cs" company="FRUGO Corp.">
// Copyright (c) FRUGO Corp.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;

namespace FrugoCorp.AspNetCore.AutoDiscoveryIAM.Features.Users.Commands.ReactivateUser;

public static class ReactivateUserDI
{
  public static IServiceCollection AddReactivateUserDI(this IServiceCollection services)
  {
    services.AddScoped<IReactivateUserRepository, ReactivateUserRepository>();
    services.AddScoped<ReactivateUserHandler>();
    return services;
  }
}
