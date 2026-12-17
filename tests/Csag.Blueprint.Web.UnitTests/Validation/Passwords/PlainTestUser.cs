namespace Csag.Blueprint.Web.UnitTests.Validation.Passwords;

/// <summary>
/// A user type that does not derive from <c>BlueprintUser</c>, so it exposes no display name.
/// </summary>
public sealed class PlainTestUser
{
    /// <summary>
    /// Gets or sets the login name.
    /// </summary>
    public string? UserName { get; set; }
}
