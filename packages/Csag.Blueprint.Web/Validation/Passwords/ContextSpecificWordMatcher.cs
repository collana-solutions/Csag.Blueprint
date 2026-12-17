namespace Csag.Blueprint.Web.Validation.Passwords;

using System.Text;

/// <summary>
/// Finds context-specific words (organisation, product or account names) inside a password. Both sides are
/// normalised first: lowercased, common character substitutions replaced by the letter they represent, and
/// everything except letters and digits removed. <c>C0ll4na-2026!</c> therefore contains <c>collana</c>.
/// <see cref="FindWord"/> finds a word anywhere in a password. <see cref="FindComposingWord"/> finds a word
/// only when the whole password consists of listed words and filler.
/// </summary>
public static class ContextSpecificWordMatcher
{
    // Marks the search state between words: no word is in progress.
    private const int NoWord = -1;

    /// <summary>
    /// Gets the fewest letters or digits a normalised word needs to be matched. Shorter words would match inside
    /// too many unrelated passwords.
    /// </summary>
    public static int MinimumWordLength => 3;

    /// <summary>
    /// Returns the first word, as given, that the normalised password contains.
    /// </summary>
    /// <param name="password">The password to search.</param>
    /// <param name="words">The words to look for. Words shorter than <see cref="MinimumWordLength"/> after normalisation are skipped.</param>
    /// <returns>The matching word, or <see langword="null"/> when the password contains none.</returns>
    public static string? FindWord(string? password, IEnumerable<string?> words)
    {
        ArgumentNullException.ThrowIfNull(words);

        if (string.IsNullOrEmpty(password))
        {
            return null;
        }

        var normalizedPassword = Normalize(password);
        foreach (var (word, normalizedWord) in GetCandidates(words))
        {
            if (normalizedPassword.Contains(normalizedWord, StringComparison.Ordinal))
            {
                return word;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the first listed word that the password consists of, or <see langword="null"/> when the
    /// password holds anything else. The password consists of the words when each of its characters is a part
    /// of a listed word or is filler. A character that is not a letter is filler. A digit or symbol that can
    /// represent a letter counts as that letter or as filler, whichever completes the match. So
    /// <c>Bluepr1nt-W3b-2026</c> consists of <c>blueprint-web</c>: <c>1</c> and <c>3</c> count as letters,
    /// and <c>-2026</c> is filler. The words can follow each other in any order and can repeat. The password
    /// needs at least one word and at least one letter. A password that holds a listed word next to other
    /// letters does not consist of the words. The matcher applies Unicode normalisation form C to the password
    /// first, so a decomposed accent and a precomposed accent give the same result. A letter outside the
    /// basic multilingual plane counts as a letter that matches no listed word.
    /// </summary>
    /// <remarks>
    /// Known gap: a listed word with a short suffix of letters, such as <c>blueprintwebabc</c>, does not match.
    /// The common-password list and the breach check remain responsible for such passwords.
    /// </remarks>
    /// <param name="password">The password to check.</param>
    /// <param name="words">The words to look for. Words shorter than <see cref="MinimumWordLength"/> after normalisation are skipped.</param>
    /// <returns>
    /// The first word in <paramref name="words"/> (list order), as given, that a valid reading of the
    /// password uses, or <see langword="null"/> when the password does not consist of the words.
    /// </returns>
    public static string? FindComposingWord(string? password, IEnumerable<string?> words)
    {
        ArgumentNullException.ThrowIfNull(words);

        if (string.IsNullOrEmpty(password))
        {
            return null;
        }

        var characters = ReadCharacters(ToNormalizationFormC(password));
        if (!characters.Any(character => character.IsLetter))
        {
            return null;
        }

        var candidates = GetCandidates(words).ToArray();
        if (candidates.Length == 0)
        {
            return null;
        }

        var normalizedWords = candidates.Select(candidate => candidate.Normalized).ToArray();
        for (var usedWord = 0; usedWord < candidates.Length; usedWord++)
        {
            if (IsMadeOf(characters, normalizedWords, usedWord))
            {
                return candidates[usedWord].Word;
            }
        }

        return null;
    }

    /// <summary>
    /// Normalises a password or word for matching.
    /// </summary>
    /// <param name="value">The text to normalise.</param>
    /// <returns>The lowercased letters and digits of <paramref name="value"/>, with substitutions replaced.</returns>
    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var builder = new StringBuilder(value.Length);
        foreach (var character in value.ToLowerInvariant())
        {
            var letter = Substitute(character);
            if (char.IsLetterOrDigit(letter))
            {
                builder.Append(letter);
            }
        }

        return builder.ToString();
    }

    private static char Substitute(char lowerCaseCharacter) =>
        lowerCaseCharacter switch
        {
            '4' or '@' => 'a',
            '8' => 'b',
            '3' => 'e',
            '9' => 'g',

            // 1, ! and | stand in for both i and l, so the two letters share one form.
            '1' or '!' or '|' or 'l' => 'i',
            '0' => 'o',
            '5' or '$' => 's',
            '7' or '+' => 't',
            _ => lowerCaseCharacter,
        };

    /// <summary>
    /// Skips blank words, normalises the others and keeps those that reach <see cref="MinimumWordLength"/>.
    /// </summary>
    private static IEnumerable<(string Word, string Normalized)> GetCandidates(IEnumerable<string?> words)
    {
        foreach (var word in words)
        {
            if (string.IsNullOrWhiteSpace(word))
            {
                continue;
            }

            var normalized = Normalize(word);
            if (normalized.Length >= MinimumWordLength)
            {
                yield return (word, normalized);
            }
        }
    }

    // Normalisation form C throws on text that is not valid Unicode, such as a lone surrogate. The matcher
    // then uses the text as given.
    private static string ToNormalizationFormC(string value)
    {
        try
        {
            return value.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            return value;
        }
    }

    private static PasswordCharacter[] ReadCharacters(string password)
    {
        var characters = new List<PasswordCharacter>(password.Length);
        foreach (var rune in password.EnumerateRunes())
        {
            characters.Add(PasswordCharacter.From(rune));
        }

        return [.. characters];
    }

    /// <summary>
    /// Searches the readings of the password for one that uses the required word and ends at the last
    /// character. A reading is a path through the states (position in the password, word being matched and
    /// position in it, required word used). The visited set keeps the search polynomial.
    /// </summary>
    private static bool IsMadeOf(PasswordCharacter[] characters, string[] words, int requiredWord)
    {
        var visited = new HashSet<SearchState>();
        var pending = new Stack<SearchState>();
        pending.Push(new SearchState(0, NoWord, 0, false));

        while (pending.Count > 0)
        {
            var state = pending.Pop();
            if (!visited.Add(state))
            {
                continue;
            }

            var (position, word, _, used) = state;
            if (position == characters.Length)
            {
                if (word == NoWord && used)
                {
                    return true;
                }

                continue;
            }

            var character = characters[position];
            if (character.CanBeFiller)
            {
                pending.Push(state with { Position = position + 1 });
            }

            if (word != NoWord)
            {
                PushNextCharacter(pending, character, words, state, requiredWord);
                continue;
            }

            for (var candidate = 0; candidate < words.Length; candidate++)
            {
                PushNextCharacter(pending, character, words, state with { Word = candidate, Offset = 0 }, requiredWord);
            }
        }

        return false;
    }

    /// <summary>
    /// Matches one password character with the next character of a word, and pushes the state that follows.
    /// A finished word returns the search to the state between words.
    /// </summary>
    private static void PushNextCharacter(Stack<SearchState> pending, PasswordCharacter character, string[] words, SearchState state, int requiredWord)
    {
        if (!character.CanBeLetter || character.Letter != words[state.Word][state.Offset])
        {
            return;
        }

        var finishesWord = state.Offset + 1 == words[state.Word].Length;
        pending.Push(finishesWord
            ? new SearchState(state.Position + 1, NoWord, 0, state.Used || state.Word == requiredWord)
            : state with { Position = state.Position + 1, Offset = state.Offset + 1 });
    }

    /// <summary>
    /// What one password character can be: the normalised letter or digit it represents, and whether it can
    /// be filler instead. A letter cannot be filler. A letter that Normalize drops, such as one outside the
    /// basic multilingual plane, is neither a match nor filler.
    /// </summary>
    private readonly record struct PasswordCharacter(char Letter, bool CanBeLetter, bool CanBeFiller, bool IsLetter)
    {
        public static PasswordCharacter From(Rune rune)
        {
            var isLetter = Rune.IsLetter(rune);
            if (!rune.IsBmp)
            {
                return new PasswordCharacter('\0', false, !isLetter, isLetter);
            }

            var letter = Substitute(char.ToLowerInvariant((char)rune.Value));
            return new PasswordCharacter(letter, char.IsLetterOrDigit(letter), !isLetter, isLetter);
        }
    }

    /// <summary>
    /// One state of the search: the position in the password, the word being matched (<see cref="NoWord"/>
    /// between words) and the position in it, and whether the required word is used.
    /// </summary>
    private readonly record struct SearchState(int Position, int Word, int Offset, bool Used);
}
