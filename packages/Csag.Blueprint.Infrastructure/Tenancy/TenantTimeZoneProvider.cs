namespace Csag.Blueprint.Infrastructure.Tenancy;

using System.Diagnostics.CodeAnalysis;
using Csag.Blueprint.Application.Abstractions.Services;
using Csag.Blueprint.Domain.Entities;
using Csag.Blueprint.Domain.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// The <see cref="ITenantTimeZoneProvider"/> of a host with the tenant manager: it reads
/// <see cref="BlueprintTenant.TimeZoneId"/> from the database, and keeps each zone for the rest of the request.
/// </summary>
/// <remarks>
/// <para>
/// A stored zone that this host cannot resolve is in UTC: the host's time zone data lacks it, and every request of
/// the tenant still works. The error is logged once per tenant and zone in the process, and at debug level after
/// that, so a host without time zone data does not log on every request. An id that no tenant has is in UTC too,
/// with a warning.
/// </para>
/// <para>
/// Scoped, because it reads the current tenant of the request and the request's database context. The cache is not
/// thread-safe: a request uses it from one thread at a time, as it uses its database context.
/// </para>
/// </remarks>
/// <typeparam name="TContext">The application's <see cref="DbContext"/> type.</typeparam>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by dependency injection.")]
internal sealed class TenantTimeZoneProvider<TContext> : ITenantTimeZoneProvider
    where TContext : DbContext
{
    private readonly TContext dbContext;
    private readonly ITenantService tenantService;
    private readonly ILogger<TenantTimeZoneProvider<TContext>> logger;
    private readonly Dictionary<Guid, TimeZoneInfo> resolved = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantTimeZoneProvider{TContext}"/> class.
    /// </summary>
    /// <param name="dbContext">The request-scoped database context that the tenant is read from.</param>
    /// <param name="tenantService">The current tenant of the request.</param>
    /// <param name="logger">The logger.</param>
    public TenantTimeZoneProvider(TContext dbContext, ITenantService tenantService, ILogger<TenantTimeZoneProvider<TContext>> logger)
    {
        this.dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        this.tenantService = tenantService ?? throw new ArgumentNullException(nameof(tenantService));
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public ValueTask<TimeZoneInfo> GetTimeZoneAsync(CancellationToken cancellationToken = default)
        => this.tenantService.CurrentTenantId is { } tenantId
            ? this.GetTimeZoneAsync(tenantId, cancellationToken)
            : ValueTask.FromResult(TimeZoneInfo.Utc);

    /// <inheritdoc/>
    public async ValueTask<TimeZoneInfo> GetTimeZoneAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (this.resolved.TryGetValue(tenantId, out var zone))
        {
            return zone;
        }

        // The root type, so the read finds the tenant whichever tenant type the application stores it as.
        var tenant = await this.dbContext.Set<BlueprintTenant>()
            .AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new { t.TimeZoneId })
            .FirstOrDefaultAsync(cancellationToken);

        if (tenant is null)
        {
            this.logger.LogWarning("No tenant has the id {TenantId}; its time zone is given as UTC.", tenantId);
            zone = TimeZoneInfo.Utc;
        }
        else
        {
            zone = this.Resolve(tenantId, tenant.TimeZoneId);
        }

        this.resolved[tenantId] = zone;
        return zone;
    }

    private TimeZoneInfo Resolve(Guid tenantId, string? timeZoneId)
    {
        if (TimeZones.TryFindIanaTimeZone(timeZoneId, out var zone))
        {
            return zone;
        }

        if (UnresolvableTenantZones.TryAdd(tenantId, timeZoneId ?? string.Empty))
        {
            this.logger.LogError(
                "Tenant {TenantId} has the time zone '{TimeZoneId}', which this host cannot resolve; the tenant is in UTC.",
                tenantId,
                timeZoneId);
        }
        else
        {
            this.logger.LogDebug(
                "Tenant {TenantId} has the unresolvable time zone '{TimeZoneId}'; the tenant is in UTC.",
                tenantId,
                timeZoneId);
        }

        return TimeZoneInfo.Utc;
    }
}
