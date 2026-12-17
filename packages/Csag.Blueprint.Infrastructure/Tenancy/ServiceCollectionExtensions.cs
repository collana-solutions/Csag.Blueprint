namespace Csag.Blueprint.Infrastructure.Tenancy;

using Csag.Blueprint.Application.Abstractions.Services;
using Csag.Blueprint.Domain.Entities;
using Csag.Blueprint.Infrastructure.Database.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

/// <summary>
/// Extension methods for shared tenancy runtime service registration.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds shared tenancy runtime services required by blueprint infrastructure.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddBlueprintTenancyRuntime(this IServiceCollection services)
    {
        services.AddScoped<ITenantService, TenantService>();

        // The tenant zone of a host without the tenant manager is UTC. AddBlueprintTenantManager puts the provider
        // that reads the database in the place of this fallback. TryAdd, so a provider that is registered before
        // this call wins.
        services.TryAddSingleton<ITenantTimeZoneProvider, UtcTenantTimeZoneProvider>();

        // Clock seam shared by every blueprint service that stamps or compares time. TryAdd, so a
        // TimeProvider registered before this call (a FakeTimeProvider in tests) wins.
        services.TryAddSingleton(TimeProvider.System);

        // Singleton is safe: TenantSaveInterceptor uses TenantContext.Current which is AsyncLocal-based,
        // providing automatic per-request isolation without requiring scoped registration.
        // AsyncLocal flows through async/await and is execution-context-bound, not instance-bound.
        services.AddSingleton<TenantSaveInterceptor>();

        // Singleton for the same reason: AuditableTimestampInterceptor reads the ambient CurrentActorContext
        // and a singleton TimeProvider, so it holds no scoped state and is safe to share across pooled
        // DbContext instances. Consumers resolve it from here when wiring their DbContext factory.
        services.AddSingleton<AuditableTimestampInterceptor>();

        return services;
    }

    /// <summary>
    /// Registers the package's <see cref="TenantManager{TUser, TTenant, TContext}"/> as the
    /// <see cref="ITenantManager{TUser, TTenant}"/> implementation, and the tenant manager as the
    /// <see cref="ITenantMembershipChecker"/>. Call this after <see cref="AddBlueprintTenancyRuntime"/>.
    /// </summary>
    /// <typeparam name="TUser">The concrete user type deriving from <see cref="BlueprintUser"/>.</typeparam>
    /// <typeparam name="TTenant">The concrete tenant type deriving from <see cref="BlueprintTenant"/>.</typeparam>
    /// <typeparam name="TContext">The application's <see cref="DbContext"/> type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddBlueprintTenantManager<TUser, TTenant, TContext>(this IServiceCollection services)
        where TUser : BlueprintUser
        where TTenant : BlueprintTenant
        where TContext : DbContext
    {
        services.AddScoped<ITenantManager<TUser, TTenant>, TenantManager<TUser, TTenant, TContext>>();

        // Resolved through the tenant manager, so an application that replaces ITenantManager answers membership
        // questions from its own implementation as well.
        services.AddScoped<ITenantMembershipChecker>(sp => sp.GetRequiredService<ITenantManager<TUser, TTenant>>());
        services.AddScoped<ITenantRoleService, TenantRoleService<TUser, TTenant, TContext>>();
        services.AddScoped<ITenantPermissionService, TenantPermissionService<TUser, TTenant, TContext>>();
        services.AddScoped<ITenantAuthorizationResolver, TenantAuthorizationResolver>();

        // The tenant zone comes from the tenant's row, so the UTC fallback goes. A provider that the application
        // registered stays: TryAdd does not replace it. The later TryAdd of the fallback finds this provider and
        // adds nothing.
        var fallback = services.FirstOrDefault(d =>
            d.ServiceType == typeof(ITenantTimeZoneProvider) && d.ImplementationType == typeof(UtcTenantTimeZoneProvider));
        if (fallback is not null)
        {
            services.Remove(fallback);
        }

        services.TryAddScoped<ITenantTimeZoneProvider, TenantTimeZoneProvider<TContext>>();
        return services;
    }
}
