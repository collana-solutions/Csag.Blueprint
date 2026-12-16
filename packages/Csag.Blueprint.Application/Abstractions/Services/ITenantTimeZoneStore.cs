namespace Csag.Blueprint.Application.Abstractions.Services;

/// <summary>
/// Reads the time zone id that a tenant stores. Implemented by the application, which knows where the tenant
/// stores its zone. The packages convert the id to a zone in <see cref="ITenantTimeZoneProvider"/>, so every
/// application applies the same rules for a missing or unknown zone.
/// </summary>
/// <remarks>
/// Register it as scoped when it reads the database. The packages register a store that knows no zone, with
/// <c>TryAdd</c>, so every tenant is in UTC until the application registers its own.
/// </remarks>
public interface ITenantTimeZoneStore
{
    /// <summary>
    /// Finds the stored zone id of one tenant.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The stored IANA id, or <see langword="null"/> when no tenant has the id or the tenant stores no zone.</returns>
    ValueTask<string?> FindTimeZoneIdAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
