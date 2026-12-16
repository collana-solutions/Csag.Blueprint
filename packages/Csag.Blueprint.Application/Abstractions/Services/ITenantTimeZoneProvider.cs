namespace Csag.Blueprint.Application.Abstractions.Services;

/// <summary>
/// Supplies the time zone of a tenant: the zone of the place whose clock gives the tenant's local readings their
/// meaning, and the zone that decides what "today" and a calendar day are for the tenant. The packages supply one
/// that reads the zone id from <see cref="ITenantTimeZoneStore"/>.
/// </summary>
/// <remarks>
/// <para>
/// The packages register it as scoped. Resolve it from the services of the request, and do not keep it in a
/// singleton.
/// </para>
/// <para>
/// Server-side work that should follow the viewer's zone instead (a date filter or an export the viewer asked for)
/// takes the zone from a declared request field and falls back to this provider only when the request carries none.
/// </para>
/// </remarks>
public interface ITenantTimeZoneProvider
{
    /// <summary>
    /// Gets the time zone of the current tenant.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the lookup.</param>
    /// <returns>
    /// The tenant's zone, or <see cref="TimeZoneInfo.Utc"/> when there is no current tenant or the tenant has
    /// no zone. Never null.
    /// </returns>
    ValueTask<TimeZoneInfo> GetTimeZoneAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the time zone of a tenant by its id. A request outside the tenant uses it: a sign-in before the session
    /// has a tenant, or a platform request that names several tenants.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">A token to cancel the lookup.</param>
    /// <returns>The tenant's zone, or <see cref="TimeZoneInfo.Utc"/> when the tenant has no zone. Never null.</returns>
    ValueTask<TimeZoneInfo> GetTimeZoneAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
