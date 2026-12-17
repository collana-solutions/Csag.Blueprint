namespace Csag.Blueprint.Web.UnitTests.Validation.Passwords;

using Csag.Blueprint.Domain.Entities;

/// <summary>
/// A <see cref="BlueprintUser"/> whose display name the test sets.
/// </summary>
/// <param name="displayName">The display name the user exposes.</param>
public sealed class DisplayNamedTestUser(string displayName) : BlueprintUser
{
    /// <inheritdoc />
    public override string DisplayName => displayName;
}
