namespace Csag.Blueprint.Infrastructure.Tenancy;

using System.Diagnostics.CodeAnalysis;
using Csag.Blueprint.Application.Abstractions.Services;

/// <summary>
/// The <see cref="ITenantTimeZoneStore"/> in effect when the application registers none: no tenant stores a zone,
/// so every tenant is in UTC.
/// </summary>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by dependency injection.")]
internal sealed class NoOpTenantTimeZoneStore : ITenantTimeZoneStore
{
    /// <inheritdoc/>
    public ValueTask<string?> FindTimeZoneIdAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => ValueTask.FromResult<string?>(null);
}
