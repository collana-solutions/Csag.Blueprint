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
        services.AddBlueprintTenantTimeZones();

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
    /// Adds the package's scoped <see cref="ITenantTimeZoneProvider"/> and an <see cref="ITenantTimeZoneStore"/> that
    /// knows no zone, so every tenant is in UTC until the application registers its own store. The provider reads the
    /// current tenant and logs, so this also adds <see cref="TenantService"/> as the <see cref="ITenantService"/> when
    /// none is registered, and the logging services. Every registration uses <c>TryAdd</c>: a service that the application registers before this call
    /// wins, and one that it registers after this call replaces the package's on resolution.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddBlueprintTenantTimeZones(this IServiceCollection services)
    {
        services.AddLogging();
        services.TryAddScoped<ITenantService, TenantService>();
        services.TryAddScoped<ITenantTimeZoneStore, NoOpTenantTimeZoneStore>();
        services.TryAddScoped<ITenantTimeZoneProvider, TenantTimeZoneProvider>();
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
        return services;
    }
}
