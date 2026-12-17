namespace Csag.Blueprint.Web.Validation.Passwords;

using Csag.Blueprint.Domain.Entities;
using Csag.Blueprint.Web.Options.Api.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

/// <summary>
/// Identity password validator that screens every password <see cref="UserManager{TUser}"/> sets (create,
/// add, change and reset) against the common-password list, the configured context-specific words, the
/// account's own email address, user name and display name (first and last name for a
/// <see cref="BlueprintUser"/>), and the breached-password check. Identity runs it next to its
/// own length and composition rules and reports every failure together, so the breach lookup is skipped for a
/// password those rules or the local checks here already refuse. Register it with
/// <c>AddBlueprintPasswordScreening()</c> on the Identity builder.
/// </summary>
/// <typeparam name="TUser">The application's user type.</typeparam>
public sealed class BlueprintPasswordValidator<TUser> : IPasswordValidator<TUser>
    where TUser : class
{
    // A name shorter than this, such as "max" or "tim", occurs in too many ordinary words ("maximum",
    // "optimistic") to refuse every password containing it.
    private const int MinimumAccountNameLength = 4;

    private static readonly char[] AccountNameSeparators = ['.', '_', '-', '+'];

    private readonly IOptions<SecuritySettings> securitySettings;
    private readonly IBreachedPasswordChecker breachedPasswordChecker;
    private readonly IStringLocalizer? localizer;

    public BlueprintPasswordValidator(
        IOptions<SecuritySettings> securitySettings,
        IBreachedPasswordChecker breachedPasswordChecker,
        IStringLocalizer? localizer = null)
    {
        this.securitySettings = securitySettings;
        this.breachedPasswordChecker = breachedPasswordChecker;
        this.localizer = localizer;
    }

    /// <inheritdoc />
    public Task<IdentityResult> ValidateAsync(UserManager<TUser> manager, TUser user, string? password)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(user);

        return string.IsNullOrEmpty(password)
            ? Task.FromResult(IdentityResult.Success)
            : this.ScreenAsync(manager, user, password);
    }

    /// <summary>
    /// Returns the email local part and the user name, each whole and split at common separators. So
    /// <c>anna.meier@example.com</c> refuses <c>Meier2026!</c> and <c>AnnaMeier!</c>. A
    /// <see cref="BlueprintUser"/> adds its display name, split at white space and the same separators.
    /// So "Anna Meier" refuses <c>Anna2026!</c>. The method omits names shorter than
    /// <see cref="MinimumAccountNameLength"/>. It lists a name that repeats an earlier name once.
    /// </summary>
    private static async Task<List<string>> GetAccountNamesAsync(UserManager<TUser> manager, TUser user)
    {
        // GetEmailAsync throws for a store without email support.
        var email = manager.SupportsUserEmail ? await manager.GetEmailAsync(user) : null;

        var names = new List<string>();
        foreach (var value in new[] { email, await manager.GetUserNameAsync(user) })
        {
            AddNameParts(names, value);
        }

        // Only the package's user base type has a display name. The display name defaults to the email
        // address, so each word follows the same local-part rule as the email address.
        if (user is BlueprintUser { DisplayName: { } displayName })
        {
            foreach (var word in displayName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                AddNameParts(names, word);
            }
        }

        return [.. names
            .Where(name => ContextSpecificWordMatcher.Normalize(name).Length >= MinimumAccountNameLength)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private static void AddNameParts(List<string> names, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var at = value.IndexOf('@', StringComparison.Ordinal);
        var localPart = at >= 0 ? value[..at] : value;
        names.Add(localPart);
        names.AddRange(localPart.Split(AccountNameSeparators, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// Determines whether a password meets Identity's own password options, as its built-in
    /// <see cref="PasswordValidator{TUser}"/> checks them (ASCII letters and digits).
    /// </summary>
    private static bool MeetsIdentityPasswordOptions(PasswordOptions options, string password)
    {
        if (password.Length < options.RequiredLength)
        {
            return false;
        }

        if (options.RequireDigit && !password.Any(char.IsAsciiDigit))
        {
            return false;
        }

        if (options.RequireLowercase && !password.Any(char.IsAsciiLetterLower))
        {
            return false;
        }

        if (options.RequireUppercase && !password.Any(char.IsAsciiLetterUpper))
        {
            return false;
        }

        if (options.RequireNonAlphanumeric && password.All(char.IsAsciiLetterOrDigit))
        {
            return false;
        }

        return options.RequiredUniqueChars <= 1 || password.Distinct().Count() >= options.RequiredUniqueChars;
    }

    private async Task<IdentityResult> ScreenAsync(UserManager<TUser> manager, TUser user, string password)
    {
        var passwordSettings = this.securitySettings.Value.PasswordSettings;
        var errors = new List<IdentityError>();

        if (CommonPasswordList.Contains(password))
        {
            errors.Add(new IdentityError { Code = PasswordScreeningErrorCodes.TooCommon, Description = PasswordScreeningMessages.TooCommon(this.localizer) });
        }

        var contextWord = ContextSpecificWordMatcher.FindComposingWord(password, passwordSettings.ContextSpecificWords);
        if (contextWord is not null)
        {
            errors.Add(new IdentityError { Code = PasswordScreeningErrorCodes.ContainsContextWord, Description = PasswordScreeningMessages.ContainsContextWord(this.localizer, contextWord) });
        }

        var accountNames = await GetAccountNamesAsync(manager, user);
        if (ContextSpecificWordMatcher.FindWord(password, accountNames) is not null)
        {
            errors.Add(new IdentityError { Code = PasswordScreeningErrorCodes.ContainsAccountName, Description = PasswordScreeningMessages.ContainsAccountName(this.localizer) });
        }

        // A password already refused locally is not sent to the breach lookup.
        if (errors.Count > 0)
        {
            return IdentityResult.Failed([.. errors]);
        }

        // Identity reports its own refusal of this password; looking it up would only cost a request.
        if (!MeetsIdentityPasswordOptions(manager.Options.Password, password))
        {
            return IdentityResult.Success;
        }

        // IPasswordValidator has no cancellation token; the configured timeout bounds the lookup.
        var breach = await this.breachedPasswordChecker.CheckAsync(password, CancellationToken.None);
        return breach switch
        {
            BreachCheckResult.Breached => IdentityResult.Failed(new IdentityError { Code = PasswordScreeningErrorCodes.Breached, Description = PasswordScreeningMessages.Breached(this.localizer) }),
            BreachCheckResult.Unavailable when !passwordSettings.BreachCheck.FailOpen =>
                IdentityResult.Failed(new IdentityError { Code = PasswordScreeningErrorCodes.BreachCheckUnavailable, Description = PasswordScreeningMessages.BreachCheckUnavailable(this.localizer) }),
            _ => IdentityResult.Success,
        };
    }
}
