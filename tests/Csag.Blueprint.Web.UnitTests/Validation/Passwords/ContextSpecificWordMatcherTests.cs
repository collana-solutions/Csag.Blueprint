namespace Csag.Blueprint.Web.UnitTests.Validation.Passwords;

using Csag.Blueprint.Web.Validation.Passwords;

/// <summary>
/// Unit tests for <see cref="ContextSpecificWordMatcher"/>: substitutions, separators, case and the minimum
/// word length.
/// </summary>
public sealed class ContextSpecificWordMatcherTests
{
    [Theory]
    [InlineData("MyCollanaPassword")]
    [InlineData("C0LL4NA!2026")]
    [InlineData("co11ana-rocks")]
    [InlineData("c.o.l.l.a.n.a")]
    [InlineData("Co!!@n@ forever")]
    public void FindWord_PasswordWithTheWordInAnyDisguise_ReturnsTheWordAsConfigured(string password)
    {
        ContextSpecificWordMatcher.FindWord(password, ["csag", "Collana"]).ShouldBe("Collana");
    }

    [Fact]
    public void FindWord_WordWithSeparators_MatchesThePasswordWithout()
    {
        ContextSpecificWordMatcher.FindWord("BlueprintWeb2026", ["blueprint-web"]).ShouldBe("blueprint-web");
    }

    [Fact]
    public void FindWord_NoWordInPassword_ReturnsNull()
    {
        ContextSpecificWordMatcher.FindWord("Tiger-Lamp-Orbit-42", ["collana", "csag"]).ShouldBeNull();
    }

    [Fact]
    public void FindWord_WordShorterThanMinimum_IsSkipped()
    {
        ContextSpecificWordMatcher.FindWord("abcdefgh", ["ab", "--"]).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FindWord_NullOrEmptyPassword_ReturnsNull(string? password)
    {
        ContextSpecificWordMatcher.FindWord(password, ["collana"]).ShouldBeNull();
    }

    [Fact]
    public void FindWord_NullOrBlankWords_AreSkipped()
    {
        ContextSpecificWordMatcher.FindWord("Collana2026", [null, " ", "collana"]).ShouldBe("collana");
    }

    [Theory]
    [InlineData("Csag-Blueprint-Web-2026!", "csag")]
    [InlineData("Admin2026!!!!", "admin")]
    [InlineData("Adm1n2026!!!!", "admin")]
    [InlineData("Bluepr1nt-W3b-2026", "blueprint-web")]
    [InlineData("BlueprintWeb2026", "blueprint-web")]
    public void FindComposingWord_PasswordMadeOfWordsAndFiller_ReturnsTheWordAsConfigured(string password, string expected)
    {
        ContextSpecificWordMatcher.FindComposingWord(password, ["csag", "blueprint-web", "admin"]).ShouldBe(expected);
    }

    [Theory]
    [InlineData("badminton-at-sunrise-2026")]
    [InlineData("sunrise-over-blueprint-web-2026")]
    [InlineData("Admin-Sunrise-2026")]
    [InlineData("2026-admin-orbit")]
    public void FindComposingWord_WordNextToOtherWords_ReturnsNull(string password)
    {
        ContextSpecificWordMatcher.FindComposingWord(password, ["csag", "blueprint-web", "admin"]).ShouldBeNull();
    }

    [Fact]
    public void FindComposingWord_ShortListedWordInsideAnotherWord_ReturnsNull()
    {
        ContextSpecificWordMatcher.FindComposingWord("I-remember-the-sunrise-2026", ["member"]).ShouldBeNull();
    }

    [Theory]
    [InlineData("Admin2026!!!!")]
    [InlineData("Admin-2026-Admin")]
    [InlineData("4dm1n_2026_1")]
    public void FindComposingWord_YearAfterAWord_DoesNotPreventTheMatch(string password)
    {
        ContextSpecificWordMatcher.FindComposingWord(password, ["admin"]).ShouldBe("admin");
    }

    [Theory]
    [InlineData("CsagAdmin1", "csag")]
    [InlineData("AdminCsag", "csag")]
    [InlineData("Admin-Admin-Admin", "admin")]
    [InlineData("Csag.Admin.Csag.Admin!", "csag")]
    [InlineData("BlueprintWebAdmin", "blueprint-web")]
    [InlineData("adminblueprintweb", "blueprint-web")]
    public void FindComposingWord_WordsInSequence_ReturnsTheFirstWordInTheListThatTheMatchUses(string password, string expected)
    {
        ContextSpecificWordMatcher.FindComposingWord(password, ["csag", "blueprint-web", "admin"]).ShouldBe(expected);
    }

    [Fact]
    public void FindComposingWord_ListedWordsThatOnlyMatchWithTheirOwnDigits_AreStillFound()
    {
        ContextSpecificWordMatcher.FindComposingWord("web2-Web2!", ["web2"]).ShouldBe("web2");
    }

    [Theory]
    [InlineData("2026!!!!")]
    [InlineData("--------")]
    [InlineData("4837+9")]
    public void FindComposingWord_PasswordWithoutLetters_ReturnsNull(string password)
    {
        ContextSpecificWordMatcher.FindComposingWord(password, ["admin", "abettg"]).ShouldBeNull();
    }

    [Theory]
    [InlineData("\U0001D412\U0001D42E\U0001D427-admin-2026")]
    [InlineData("\U0001D412\U0001D42E\U0001D427admin")]
    public void FindComposingWord_LetterOutsideTheBasicMultilingualPlane_CountsAsALetter(string password)
    {
        ContextSpecificWordMatcher.FindComposingWord(password, ["admin"]).ShouldBeNull();
    }

    [Fact]
    public void FindComposingWord_OnlyLettersOutsideTheBasicMultilingualPlane_HaveNoMatch()
    {
        ContextSpecificWordMatcher.FindComposingWord("\U0001D412\U0001D42E\U0001D427", ["admin"]).ShouldBeNull();
    }

    [Fact]
    public void FindComposingWord_SymbolOutsideTheBasicMultilingualPlane_IsFiller()
    {
        ContextSpecificWordMatcher.FindComposingWord("admin-\U0001F600-2026", ["admin"]).ShouldBe("admin");
    }

    [Theory]
    [InlineData("a\u0301dmin2026")]
    [InlineData("\u00E1dmin2026")]
    public void FindComposingWord_AccentedLetter_IsALetterInEveryUnicodeForm(string password)
    {
        ContextSpecificWordMatcher.FindComposingWord(password, ["admin"]).ShouldBeNull();
    }

    [Fact]
    public void FindComposingWord_LoneSurrogate_DoesNotThrow()
    {
        ContextSpecificWordMatcher.FindComposingWord("admin-\uD800-2026", ["admin"]).ShouldBe("admin");
    }

    [Fact]
    public void FindComposingWord_WordWithASuffixOfLetters_IsAcceptedAsAKnownGap()
    {
        // The matcher accepts this on purpose: a listed word with a short suffix of letters is not refused.
        // The common-password list and the breach check remain responsible for weak remainders.
        ContextSpecificWordMatcher.FindComposingWord("blueprintwebabc", ["blueprint-web"]).ShouldBeNull();
    }

    [Fact]
    public void FindComposingWord_WordShorterThanMinimum_IsSkipped()
    {
        ContextSpecificWordMatcher.FindComposingWord("ab-ab-ab", ["ab", "--"]).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FindComposingWord_NullOrEmptyPassword_ReturnsNull(string? password)
    {
        ContextSpecificWordMatcher.FindComposingWord(password, ["collana"]).ShouldBeNull();
    }

    [Fact]
    public void FindComposingWord_NullOrBlankWords_AreSkipped()
    {
        ContextSpecificWordMatcher.FindComposingWord("Collana2026", [null, " ", "collana"]).ShouldBe("collana");
    }

    [Fact]
    public void FindComposingWord_NullWords_Throws()
    {
        Should.Throw<ArgumentNullException>(() => ContextSpecificWordMatcher.FindComposingWord("Collana2026", null!));
    }

    [Fact]
    public void FindComposingWord_LongPasswordOfRepeatedLetters_FinishesQuickly()
    {
        var password = new string('a', 100) + "b";

        ContextSpecificWordMatcher.FindComposingWord(password, ["aaa", "aa", "aaaa"]).ShouldBeNull();
    }

    [Theory]
    [InlineData("P@$$w0rd", "password")]
    [InlineData("Blue-Print_2026", "biueprint2o26")]
    [InlineData("4837+9", "abettg")]
    [InlineData("ILLINOIS", "iiiinois")]
    public void Normalize_ReplacesSubstitutionsAndDropsSeparators(string value, string expected)
    {
        ContextSpecificWordMatcher.Normalize(value).ShouldBe(expected);
    }
}
