namespace Csag.Blueprint.Web.Validation.Passwords;

using System.Text;

/// <summary>
/// Finds context-specific words (organisation, product or account names) inside a password. Both sides are
/// normalised first: lowercased, common character substitutions replaced by the letter they stand for, and
/// everything except letters and digits removed. <c>C0ll4na-2026!</c> therefore contains <c>collana</c>.
/// <see cref="FindWord"/> finds a word anywhere in a password. <see cref="FindComposingWord"/> finds a word
/// only when the whole password is made of listed words and filler.
/// </summary>
public static class ContextSpecificWordMatcher
{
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
        foreach (var word in words)
        {
            if (string.IsNullOrWhiteSpace(word))
            {
                continue;
            }

            var normalizedWord = Normalize(word);
            if (normalizedWord.Length >= MinimumWordLength && normalizedPassword.Contains(normalizedWord, StringComparison.Ordinal))
            {
                return word;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the first listed word that the password is made of, or <see langword="null"/> when the password
    /// holds anything else. The password is made of the words when each of its characters is a part of a listed
    /// word or is filler. A character that is not a letter is filler. A digit or symbol that can stand for a
    /// letter counts as that letter or as filler, whichever completes the match. So <c>Bluepr1nt-W3b-2026</c>
    /// is made of <c>blueprint-web</c>: <c>1</c> and <c>3</c> count as letters, and <c>-2026</c> is filler.
    /// The words can follow each other in any order and can repeat. The password needs at least one word and at
    /// least one letter. A password that holds a listed word next to other letters is not made of the words.
    /// </summary>
    /// <remarks>
    /// Known gap: a listed word with a short suffix of letters, such as <c>blueprintwebabc</c>, is not found.
    /// The common-password list and the breach check stay responsible for such passwords.
    /// </remarks>
    /// <param name="password">The password to check.</param>
    /// <param name="words">The words to look for. Words shorter than <see cref="MinimumWordLength"/> after normalisation are skipped.</param>
    /// <returns>
    /// The first word in <paramref name="words"/>, as given, that some reading of the password uses, or
    /// <see langword="null"/> when the password is not made of the words.
    /// </returns>
    public static string? FindComposingWord(string? password, IEnumerable<string?> words)
    {
        ArgumentNullException.ThrowIfNull(words);

        if (string.IsNullOrEmpty(password) || !password.Any(char.IsLetter))
        {
            return null;
        }

        var candidates = new List<(string Word, string Normalized)>();
        foreach (var word in words)
        {
            if (string.IsNullOrWhiteSpace(word))
            {
                continue;
            }

            var normalized = Normalize(word);
            if (normalized.Length >= MinimumWordLength)
            {
                candidates.Add((word, normalized));
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var characters = new PasswordCharacter[password.Length];
        for (var index = 0; index < password.Length; index++)
        {
            characters[index] = PasswordCharacter.From(password[index]);
        }

        var normalizedWords = candidates.Select(candidate => candidate.Normalized).ToArray();
        for (var target = 0; target < candidates.Count; target++)
        {
            if (IsMadeOf(characters, normalizedWords, target))
            {
                return candidates[target].Word;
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
    /// Searches the readings of the password for one that uses the target word and ends at the last character.
    /// A reading is a path through the states (position in the password, word being matched and position in
    /// it, target word used). The visited set keeps the search polynomial.
    /// </summary>
    private static bool IsMadeOf(PasswordCharacter[] characters, string[] words, int target)
    {
        var visited = new HashSet<SearchState>();
        var pending = new Stack<SearchState>();
        pending.Push(new SearchState(0, -1, 0, false));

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
                if (word < 0 && used)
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

            if (word >= 0)
            {
                Advance(pending, character, words, state, target);
                continue;
            }

            for (var candidate = 0; candidate < words.Length; candidate++)
            {
                Advance(pending, character, words, state with { Word = candidate, Offset = 0 }, target);
            }
        }

        return false;
    }

    /// <summary>
    /// Matches one password character with the next character of a word, and pushes the state that follows.
    /// A finished word returns to the state between words.
    /// </summary>
    private static void Advance(Stack<SearchState> pending, PasswordCharacter character, string[] words, SearchState state, int target)
    {
        if (!character.CanBeLetter || character.Letter != words[state.Word][state.Offset])
        {
            return;
        }

        var finishesWord = state.Offset + 1 == words[state.Word].Length;
        pending.Push(finishesWord
            ? new SearchState(state.Position + 1, -1, 0, state.Used || state.Word == target)
            : state with { Position = state.Position + 1, Offset = state.Offset + 1 });
    }

    /// <summary>
    /// What one password character can be: the normalised letter or digit it stands for, and whether it can
    /// be filler instead. A letter cannot be filler.
    /// </summary>
    private readonly record struct PasswordCharacter(char Letter, bool CanBeLetter, bool CanBeFiller)
    {
        public static PasswordCharacter From(char character)
        {
            var letter = Substitute(char.ToLowerInvariant(character));
            return new PasswordCharacter(letter, char.IsLetterOrDigit(letter), !char.IsLetter(character));
        }
    }

    /// <summary>
    /// One state of the search: the position in the password, the word being matched (-1 between words) and
    /// the position in it, and whether the target word is used.
    /// </summary>
    private readonly record struct SearchState(int Position, int Word, int Offset, bool Used);
}
