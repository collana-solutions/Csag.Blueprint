namespace Csag.Blueprint.Infrastructure.UnitTests.Tenancy;

using Csag.Blueprint.Application.Abstractions.Services;
using Csag.Blueprint.Application.TableView;
using Csag.Blueprint.Infrastructure.TableView;
using Csag.Blueprint.Infrastructure.Tenancy;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Unit tests for the tenant zone registrations that the tenancy and table view registrations add with
/// <c>TryAdd</c>: the package's scoped <see cref="ITenantTimeZoneProvider"/> over a store that knows no zone, so an
/// application store or provider wins whichever order it is registered in.
/// </summary>
public sealed class TenantTimeZoneProviderRegistrationTests
{
    [Fact]
    public async Task Registrations_WithoutApplicationStore_AnswerUtc()
    {
        var services = CreateServices();

        services.AddBlueprintTenancyRuntime();
        services.AddBlueprintTableViewCore();

        services.Count(d => d.ServiceType == typeof(ITenantTimeZoneProvider)).ShouldBe(1);
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var zones = scope.ServiceProvider.GetRequiredService<ITenantTimeZoneProvider>();
        (await zones.GetTimeZoneAsync(Guid.NewGuid(), TestContext.Current.CancellationToken)).ShouldBe(TimeZoneInfo.Utc);
    }

    [Fact]
    public void Registrations_RegisterTheProviderAsScoped()
    {
        // The provider reads the current tenant of the request and a store that usually reads the database, and a
        // singleton would keep the zones it cached for the life of the process.
        var services = CreateServices();

        services.AddBlueprintTenancyRuntime();

        services.Single(d => d.ServiceType == typeof(ITenantTimeZoneProvider)).Lifetime.ShouldBe(ServiceLifetime.Scoped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Registrations_WithApplicationStore_AnswerItsZone(bool applicationFirst)
    {
        var services = CreateServices();

        if (applicationFirst)
        {
            services.AddScoped<ITenantTimeZoneStore, ZurichStore>();
        }

        services.AddBlueprintTenancyRuntime();
        services.AddBlueprintTableViewCore();

        if (!applicationFirst)
        {
            services.AddScoped<ITenantTimeZoneStore, ZurichStore>();
        }

        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var zone = await scope.ServiceProvider.GetRequiredService<ITenantTimeZoneProvider>()
            .GetTimeZoneAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);
        zone.Id.ShouldBe("Europe/Zurich");
        scope.ServiceProvider.GetRequiredService<ITableViewExecutor>().ShouldNotBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Registrations_WithApplicationProvider_ResolveIt(bool applicationFirst)
    {
        var services = CreateServices();

        if (applicationFirst)
        {
            services.AddScoped<ITenantTimeZoneProvider, FixedTenantTimeZoneProvider>();
        }

        services.AddBlueprintTenancyRuntime();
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
        // A host that registers neither logging nor the tenancy runtime.
        var services = CreateServices();

        services.AddBlueprintTableViewCore();

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ITableViewExecutor>().ShouldNotBeNull();
        (await scope.ServiceProvider.GetRequiredService<ITenantTimeZoneProvider>().GetTimeZoneAsync(TestContext.Current.CancellationToken))
            .ShouldBe(TimeZoneInfo.Utc);
    }

    private static ServiceCollection CreateServices() => new();

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by dependency injection.")]
    private sealed class ZurichStore : ITenantTimeZoneStore
    {
        public ValueTask<string?> FindTimeZoneIdAsync(Guid tenantId, CancellationToken cancellationToken = default)
            => ValueTask.FromResult<string?>("Europe/Zurich");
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
