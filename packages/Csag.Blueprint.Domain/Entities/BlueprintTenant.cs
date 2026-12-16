namespace Csag.Blueprint.Domain.Entities;

using Csag.Blueprint.Domain.Contracts;

/// <summary>
/// Blueprint-owned canonical tenant entity. Applications extend this class to add
/// domain-specific tenant properties (e.g., branding, subscription tier).
/// </summary>
public class BlueprintTenant : IAuditable
{
    /// <summary>
    /// Gets or sets the unique identifier for the tenant.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the name of the tenant.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the IANA id of the tenant zone (for example <c>Europe/Zurich</c>): the zone of the place whose
    /// clock gives the tenant's local readings their meaning, and the zone that decides what "today" is for the
    /// tenant. Every tenant has one. The column is required, and the tenant manager refuses an id that this host
    /// cannot resolve.
    /// </summary>
    public string TimeZoneId { get; set; } = null!;

    /// <summary>
    /// Gets or sets the timestamp when the tenant was created.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Gets or sets the timestamp when the tenant was last updated.
    /// </summary>
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <inheritdoc/>
    public string? CreatedByActor { get; set; }

    /// <inheritdoc/>
    public string? UpdatedByActor { get; set; }
}
