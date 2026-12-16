namespace Csag.Blueprint.Infrastructure.UnitTests.Tenancy;

using Csag.Blueprint.Application.Abstractions.Services;
using Csag.Blueprint.Application.TableView;
using Csag.Blueprint.Infrastructure.TableView;
using Csag.Blueprint.Infrastructure.Tenancy;
using Csag.Blueprint.Tests.Shared.Database;
using Csag.Blueprint.Tests.Shared.Entities;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Unit tests for the <see cref="ITenantTimeZoneProvider"/> registrations: the UTC fallback of a host without the
/// tenant manager, the provider that reads the database once the tenant manager is registered, and an application
/// provider, which wins whichever order it is registered in.
/// </summary>
public sealed class TenantTimeZoneProviderRegistrationTests
{
    [Fact]
    public async Task Fallback_AnswersUtc()
    {
        var fallback = new UtcTenantTimeZoneProvider();

        (await fallback.GetTimeZoneAsync(TestContext.Current.CancellationToken)).ShouldBe(TimeZoneInfo.Utc);
        (await fallback.GetTimeZoneAsync(Guid.NewGuid(), TestContext.Current.CancellationToken)).ShouldBe(TimeZoneInfo.Utc);
    }

    [Fact]
    public void Registrations_WithoutTheTenantManager_RegisterOneUtcFallback()
    {
        var services = new ServiceCollection();

        services.AddBlueprintTenancyRuntime();
        services.AddBlueprintTableViewCore();

        using var provider = services.BuildServiceProvider(validateScopes: true);
        services.Count(d => d.ServiceType == typeof(ITenantTimeZoneProvider)).ShouldBe(1);
        provider.GetRequiredService<ITenantTimeZoneProvider>().ShouldBeOfType<UtcTenantTimeZoneProvider>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Registrations_WithTheTenantManager_RegisterTheScopedProviderThatReadsTheDatabase(bool tenantManagerFirst)
    {
        var services = new ServiceCollection();

        if (tenantManagerFirst)
        {
            services.AddBlueprintTenantManager<TestUser, TestTenant, TestDbContext>();
        }

        services.AddBlueprintTenancyRuntime();
        services.AddBlueprintTableViewCore();

        if (!tenantManagerFirst)
        {
            services.AddBlueprintTenantManager<TestUser, TestTenant, TestDbContext>();
        }

        // The provider reads the current tenant of the request and the request's database context, so it is scoped.
        var registration = services.Single(d => d.ServiceType == typeof(ITenantTimeZoneProvider));
        registration.Lifetime.ShouldBe(ServiceLifetime.Scoped);
        registration.ImplementationType.ShouldNotBeNull().Name.ShouldStartWith("TenantTimeZoneProvider");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Registrations_WithApplicationProvider_ResolveIt(bool applicationFirst)
    {
        var services = new ServiceCollection();

        if (applicationFirst)
        {
            services.AddScoped<ITenantTimeZoneProvider, FixedTenantTimeZoneProvider>();
        }

        services.AddBlueprintTenancyRuntime();
        services.AddBlueprintTenantManager<TestUser, TestTenant, TestDbContext>();
        services.AddBlueprintTableViewCore();

        if (!applicationFirst)
        {
            services.AddScoped<ITenantTimeZoneProvider, FixedTenantTimeZoneProvider>();
        }

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantTimeZoneProvider>().ShouldBeOfType<FixedTenantTimeZoneProvider>();
        scope.ServiceProvider.GetRequiredService<ITableViewExecutor>().ShouldNotBeNull();
    }

    [Fact]
    public async Task TableViewCoreAlone_ResolvesTheExecutorAndAnswersUtc()
    {
        // A host that registers neither the tenancy runtime nor the tenant manager.
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddBlueprintTableViewCore();

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ITableViewExecutor>().ShouldNotBeNull();
        (await scope.ServiceProvider.GetRequiredService<ITenantTimeZoneProvider>().GetTimeZoneAsync(TestContext.Current.CancellationToken))
            .ShouldBe(TimeZoneInfo.Utc);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by dependency injection.")]
    private sealed class FixedTenantTimeZoneProvider : ITenantTimeZoneProvider
    {
        public ValueTask<TimeZoneInfo> GetTimeZoneAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(TimeZoneInfo.Utc);

        public ValueTask<TimeZoneInfo> GetTimeZoneAsync(Guid tenantId, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(TimeZoneInfo.Utc);
    }
}
