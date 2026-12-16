namespace Csag.Blueprint.Infrastructure.UnitTests.Tenancy;

using Csag.Blueprint.Application.Abstractions.Services;
using Csag.Blueprint.Infrastructure.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

/// <summary>
/// Unit tests for the package's <see cref="ITenantTimeZoneProvider"/>, as <c>AddBlueprintTenantTimeZones</c>
/// registers it: the zone a tenant stores, read through <see cref="ITenantTimeZoneStore"/>, and UTC when there is no
/// tenant, the tenant stores no zone, or this host cannot resolve the stored zone.
/// </summary>
public sealed class TenantTimeZoneProviderTests : IDisposable
{
    private static readonly Guid ZurichTenantId = Guid.NewGuid();
    private static readonly Guid NewYorkTenantId = Guid.NewGuid();

    // The provider logs an unresolvable zone once per tenant in the process, so each test stores its own tenants.
    private readonly Dictionary<Guid, string> storedZones = new()
    {
        [ZurichTenantId] = "Europe/Zurich",
        [NewYorkTenantId] = "America/New_York",
    };

    private readonly CountingStore store;

    private readonly RecordingLoggerProvider logs = new();
    private readonly List<IDisposable> disposables = [];

    public TenantTimeZoneProviderTests()
    {
        this.store = new CountingStore(this.storedZones);
    }

    [Fact]
    public async Task GetTimeZoneAsync_CurrentTenant_ReturnsItsStoredZone()
    {
        var zone = await this.CreateProvider(currentTenantId: ZurichTenantId).GetTimeZoneAsync(TestContext.Current.CancellationToken);

        zone.Id.ShouldBe("Europe/Zurich");
    }

    [Fact]
    public async Task GetTimeZoneAsync_NoCurrentTenant_ReturnsUtc()
    {
        var zone = await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(TestContext.Current.CancellationToken);

        zone.ShouldBe(TimeZoneInfo.Utc);
        this.store.Reads.ShouldBe(0);
    }

    [Fact]
    public async Task GetTimeZoneAsync_ByTenantId_ReturnsThatTenantsZoneOutsideAnyTenant()
    {
        var provider = this.CreateProvider(currentTenantId: null);

        var zurich = await provider.GetTimeZoneAsync(ZurichTenantId, TestContext.Current.CancellationToken);
        var newYork = await provider.GetTimeZoneAsync(NewYorkTenantId, TestContext.Current.CancellationToken);

        zurich.Id.ShouldBe("Europe/Zurich");
        newYork.Id.ShouldBe("America/New_York");
    }

    [Fact]
    public async Task GetTimeZoneAsync_TenantWithoutStoredZone_ReturnsUtcWithoutLogging()
    {
        var zone = await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        zone.ShouldBe(TimeZoneInfo.Utc);
        this.logs.Entries.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetTimeZoneAsync_BlankStoredZone_ReturnsUtcWithoutLogging(string storedZone)
    {
        var tenantId = this.StoreZone(storedZone);

        var zone = await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);

        zone.ShouldBe(TimeZoneInfo.Utc);
        this.logs.Entries.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Nowhere/Land")]
    [InlineData("W. Europe Standard Time")]
    public async Task GetTimeZoneAsync_ZoneThisHostCannotResolve_ReturnsUtcAndLogsAnError(string storedZone)
    {
        var tenantId = this.StoreZone(storedZone);

        var zone = await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);

        zone.ShouldBe(TimeZoneInfo.Utc);
        var entry = this.logs.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Message.ShouldContain(storedZone);
    }

    [Fact]
    public async Task GetTimeZoneAsync_ZoneThisHostCannotResolve_LogsTheErrorOncePerTenant()
    {
        var tenantId = this.StoreZone("Nowhere/Land");

        // Two providers stand for two requests.
        await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);
        await this.CreateProvider(currentTenantId: null).GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);

        this.logs.Entries.Select(e => e.Level).ShouldBe([LogLevel.Error, LogLevel.Debug]);
    }

    [Fact]
    public async Task GetTimeZoneAsync_ZoneThisHostCannotResolve_ReadsTheStoreOncePerRequest()
    {
        var tenantId = this.StoreZone("Nowhere/Land");
        var provider = this.CreateProvider(currentTenantId: null);

        await provider.GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);
        await provider.GetTimeZoneAsync(tenantId, TestContext.Current.CancellationToken);

        this.store.Reads.ShouldBe(1);
        this.logs.Entries.Count.ShouldBe(1);
    }

    [Fact]
    public async Task GetTimeZoneAsync_SameTenantTwice_ReadsTheStoreOnce()
    {
        var provider = this.CreateProvider(currentTenantId: ZurichTenantId);

        await provider.GetTimeZoneAsync(TestContext.Current.CancellationToken);
        await provider.GetTimeZoneAsync(ZurichTenantId, TestContext.Current.CancellationToken);

        this.store.Reads.ShouldBe(1);
    }

    public void Dispose()
    {
        foreach (var disposable in this.disposables)
        {
            disposable.Dispose();
        }

        this.logs.Dispose();
    }

    private Guid StoreZone(string timeZoneId)
    {
        var tenantId = Guid.NewGuid();
        this.storedZones[tenantId] = timeZoneId;
        return tenantId;
    }

    private ITenantTimeZoneProvider CreateProvider(Guid? currentTenantId)
    {
        var tenantService = new Mock<ITenantService>();
        tenantService.SetupGet(t => t.CurrentTenantId).Returns(currentTenantId);

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(this.logs).SetMinimumLevel(LogLevel.Debug));
        services.AddSingleton(tenantService.Object);
        services.AddSingleton<ITenantTimeZoneStore>(this.store);
        services.AddBlueprintTenantTimeZones();

        var root = services.BuildServiceProvider(validateScopes: true);
        var scope = root.CreateScope();
        this.disposables.Add(scope);
        this.disposables.Add(root);
        return scope.ServiceProvider.GetRequiredService<ITenantTimeZoneProvider>();
    }

    private sealed class CountingStore(IReadOnlyDictionary<Guid, string> zones) : ITenantTimeZoneStore
    {
        public int Reads { get; private set; }

        public ValueTask<string?> FindTimeZoneIdAsync(Guid tenantId, CancellationToken cancellationToken = default)
        {
            this.Reads++;
            return ValueTask.FromResult(zones.GetValueOrDefault(tenantId));
        }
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
