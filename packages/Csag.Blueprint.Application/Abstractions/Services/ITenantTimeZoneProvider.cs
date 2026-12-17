namespace Csag.Blueprint.Application.Abstractions.Services;

/// <summary>
/// Supplies the tenant zone: the zone of the place whose clock gives the tenant's local readings their meaning, and
/// the zone that decides what "today" and a calendar day are for the tenant. The packages supply the provider. It
/// reads <c>BlueprintTenant.TimeZoneId</c> in a host that registers the tenant manager, and it answers UTC for every
/// tenant in a host that does not.
/// </summary>
/// <remarks>
/// <para>
/// The provider that reads the database is scoped. Resolve the provider from the services of the request, and do
/// not keep it in a singleton.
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
    /// <returns>
    /// The tenant's zone. <see cref="TimeZoneInfo.Utc"/> when this host cannot resolve the stored zone, and when no
    /// tenant has the id: the provider does not tell whether a tenant exists. Never null.
    /// </returns>
    ValueTask<TimeZoneInfo> GetTimeZoneAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
