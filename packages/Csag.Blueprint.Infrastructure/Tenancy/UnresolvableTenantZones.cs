namespace Csag.Blueprint.Infrastructure.Tenancy;

using System.Collections.Concurrent;

/// <summary>
/// The tenant zones that this process logged as unresolvable. The set is outside the generic
/// <see cref="TenantTimeZoneProvider{TContext}"/>, so the process has one set whichever context type the provider is
/// closed over.
/// </summary>
internal static class UnresolvableTenantZones
{
    private static readonly ConcurrentDictionary<(Guid TenantId, string TimeZoneId), bool> Logged = new();

    /// <summary>
    /// Records a tenant and its stored zone id.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="timeZoneId">The stored zone id that this host cannot resolve.</param>
    /// <returns><see langword="true"/> when the process records this tenant and zone id for the first time.</returns>
    public static bool TryAdd(Guid tenantId, string timeZoneId) => Logged.TryAdd((tenantId, timeZoneId), true);
}
