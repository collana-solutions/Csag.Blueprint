namespace Csag.Blueprint.Infrastructure.UnitTests.Tenancy;

using Csag.Blueprint.Application.Abstractions.Services;
using Csag.Blueprint.Domain.Entities;
using Csag.Blueprint.Infrastructure.Tenancy;
using Csag.Blueprint.Testing.Unit;
using Csag.Blueprint.Tests.Shared.Database;
using Csag.Blueprint.Tests.Shared.Entities;
using Csag.Blueprint.Tests.Shared.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

/// <summary>
/// Unit tests for the <see cref="ITenantTimeZoneProvider"/> that <c>AddBlueprintTenantManager</c> registers: the
/// zone in the tenant's row, and UTC when there is no current tenant, when no tenant has the id, or when this host
/// cannot resolve the stored zone.
/// </summary>
public sealed class TenantTimeZoneProviderTests : IDisposable
{
    private readonly TestDbContextScope<TestDbContext> database = TestDbContextFactory.CreateInMemoryDbContext();
    private readonly RecordingLoggerProvider logs = new();
    private readonly List<IDisposable> disposables = [];

    [Fact]
    public async Task GetTimeZoneAsync_CurrentTenant_ReturnsItsStoredZone()
    {
        var tenantId = await this.StoreTenantAsync("Europe/Zurich");

        var zone = await this.CreateProvider(tenantId).GetTimeZoneAsync(TestContext.Current.CancellationToken);

        zone.Id.ShouldBe("Europe/Zurich");
        this.logs.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetTimeZoneAsync_NoCurrentTenant_ReturnsUtc()
    {
        await this.StoreTenantAsync("Europe/Zurich");

        var zone = await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(TestContext.Current.CancellationToken);

        zone.ShouldBe(TimeZoneInfo.Utc);
        this.logs.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetTimeZoneAsync_ByTenantId_ReturnsThatTenantsZoneOutsideAnyTenant()
    {
        // A sign-in, or a platform request that names several tenants: the request has no tenant of its own.
        var zurichTenantId = await this.StoreTenantAsync("Europe/Zurich");
        var newYorkTenantId = await this.StoreTenantAsync("America/New_York");
        var provider = this.CreateProvider(currentTenantId: null);

        var zurich = await provider.GetTimeZoneAsync(zurichTenantId, TestContext.Current.CancellationToken);
        var newYork = await provider.GetTimeZoneAsync(newYorkTenantId, TestContext.Current.CancellationToken);

        zurich.Id.ShouldBe("Europe/Zurich");
        newYork.Id.ShouldBe("America/New_York");
    }

    [Fact]
    public async Task GetTimeZoneAsync_TenantOfTheRootType_ReturnsItsStoredZone()
    {
        // The table holds the package's tenant type and the application's. The provider reads both.
        var tenantId = Guid.NewGuid();
        this.database.Context.Set<BlueprintTenant>().Add(new BlueprintTenant { Id = tenantId, Name = "Root", TimeZoneId = "Asia/Tokyo" });
        await this.database.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var zone = await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);

        zone.Id.ShouldBe("Asia/Tokyo");
    }

    [Fact]
    public async Task GetTimeZoneAsync_IdThatNoTenantHas_ReturnsUtcAndLogsAWarning()
    {
        await this.StoreTenantAsync("Europe/Zurich");
        var unknownTenantId = Guid.NewGuid();

        var zone = await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(unknownTenantId, TestContext.Current.CancellationToken);

        zone.ShouldBe(TimeZoneInfo.Utc);
        var entry = this.logs.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Message.ShouldContain(unknownTenantId.ToString());
    }

    [Theory]
    [InlineData("Nowhere/Land")]
    [InlineData("W. Europe Standard Time")]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetTimeZoneAsync_ZoneThisHostCannotResolve_ReturnsUtcAndLogsAnError(string storedZone)
    {
        // A row that was written past the tenant manager, or a zone that this host's time zone data lacks.
        var tenantId = await this.StoreTenantAsync(storedZone);

        var zone = await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);

        zone.ShouldBe(TimeZoneInfo.Utc);
        var entry = this.logs.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Message.ShouldContain($"'{storedZone}'");
    }

    [Fact]
    public async Task GetTimeZoneAsync_ZoneThisHostCannotResolve_LogsTheErrorOncePerTenantAndZone()
    {
        var tenantId = await this.StoreTenantAsync("Nowhere/Land");

        // Two providers stand for two requests.
        await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);
        await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);

        this.logs.Entries.Select(e => e.Level).ShouldBe([LogLevel.Error, LogLevel.Debug]);
    }

    [Fact]
    public async Task GetTimeZoneAsync_ManyTenantsWithUnresolvableZones_LogsAnErrorForEachOne()
    {
        // The process puts no limit on the tenants that it reports, so a tenant that breaks later is reported too.
        const int tenantCount = 150;
        var provider = this.CreateProvider(currentTenantId: null);

        for (var i = 0; i < tenantCount; i++)
        {
            var tenantId = await this.StoreTenantAsync("Nowhere/Land");
            await provider.GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);
        }

        this.logs.Entries.Count(e => e.Level == LogLevel.Error).ShouldBe(tenantCount);
    }

    [Fact]
    public async Task GetTimeZoneAsync_SameTenantTwice_KeepsTheZoneForTheRequest()
    {
        var tenantId = await this.StoreTenantAsync("Europe/Zurich");
        var provider = this.CreateProvider(currentTenantId: null);

        var first = await provider.GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);
        var tenant = await this.database.Context.Tenants.SingleAsync(t => t.Id == tenantId, TestContext.Current.CancellationToken);
        tenant.TimeZoneId = "America/New_York";
        await this.database.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var second = await provider.GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);

        // The second answer is the first one, so the provider did not read the row again.
        first.Id.ShouldBe("Europe/Zurich");
        second.ShouldBeSameAs(first);
    }

    [Fact]
    public async Task GetTimeZoneAsync_IdThatNoTenantHasTwice_LogsTheWarningOncePerRequest()
    {
        var unknownTenantId = Guid.NewGuid();
        var provider = this.CreateProvider(currentTenantId: null);

        await provider.GetTimeZoneAsync(unknownTenantId, TestContext.Current.CancellationToken);
        await provider.GetTimeZoneAsync(unknownTenantId, TestContext.Current.CancellationToken);

        this.logs.Entries.Count.ShouldBe(1);
    }

    public void Dispose()
    {
        foreach (var disposable in this.disposables)
        {
            disposable.Dispose();
        }

        this.logs.Dispose();
        this.database.Dispose();
    }

    private async Task<Guid> StoreTenantAsync(string timeZoneId)
    {
        // The provider logs an unresolvable zone once per tenant in the process, so each test stores its own tenants.
        var tenantId = Guid.NewGuid();
        this.database.Context.Tenants.Add(new TestTenant { Id = tenantId, Name = "Tenant", TimeZoneId = timeZoneId });
        await this.database.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return tenantId;
    }

    private ITenantTimeZoneProvider CreateProvider(Guid? currentTenantId)
    {
        var tenantService = new Mock<ITenantService>();
        tenantService.SetupGet(t => t.CurrentTenantId).Returns(currentTenantId);

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(this.logs).SetMinimumLevel(LogLevel.Debug));
        services.AddSingleton(tenantService.Object);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped(_ => this.database.Context);
        services.AddBlueprintTenantManager<TestUser, TestTenant, TestDbContext>();

        var root = services.BuildServiceProvider(validateScopes: true);
        var scope = root.CreateScope();
        this.disposables.Add(scope);
        this.disposables.Add(root);
        return scope.ServiceProvider.GetRequiredService<ITenantTimeZoneProvider>();
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new RecordingLogger(this.Entries);

        public void Dispose()
        {
        }
    }

    private sealed class RecordingLogger(List<(LogLevel Level, string Message)> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            entries.Add((logLevel, formatter(state, exception)));
        }
    }
}
