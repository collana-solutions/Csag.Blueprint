namespace Csag.Blueprint.Infrastructure.Tenancy;

using Csag.Blueprint.Application.Abstractions.Services;

/// <summary>
/// The <see cref="ITenantTimeZoneProvider"/> of a host that does not register the tenant manager: every tenant is
/// in UTC. <c>AddBlueprintTenantManager</c> puts the provider that reads the tenant zone from the database in its
/// place.
/// </summary>
public sealed class UtcTenantTimeZoneProvider : ITenantTimeZoneProvider
{
    /// <inheritdoc/>
    public ValueTask<TimeZoneInfo> GetTimeZoneAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(TimeZoneInfo.Utc);

    /// <inheritdoc/>
    public ValueTask<TimeZoneInfo> GetTimeZoneAsync(Guid tenantId, CancellationToken cancellationToken = default) => ValueTask.FromResult(TimeZoneInfo.Utc);
}
