---
"@collana-solutions/csag-blueprint-web": minor
---

A configured context-specific word no longer refuses a password that only contains it

`ContextSpecificWords` now refuses a password only when the password is made of listed words and filler. Filler is each character that is not a letter. A digit or symbol that can stand for a letter counts as that letter or as filler, whichever completes the match. With `blueprint-web` listed, `Bluepr1nt-W3b-2026` and `BlueprintWeb2026!` are refused. A passphrase that holds a listed word next to other words, such as `sunrise-over-blueprint-web-2026`, is accepted. A word with a short suffix of letters, such as `blueprintwebabc`, is accepted too. The common-password list and the breach check stay responsible for such passwords.

`WithStrongPasswordRules` and `BlueprintPasswordValidator<TUser>` apply the same rule. The default refusal text is now `This password is too close to "{Word}". Choose one that is harder to guess`. The error code `PasswordContainsContextWord`, the translation key `Validation.PasswordContainsContextWord` and the `{Word}` placeholder do not change. An application that translates the key keeps its own text.

`ContextSpecificWordMatcher` has a new method, `FindComposingWord(string? password, IEnumerable<string?> words)`, that returns the first listed word the password is made of. `FindWord`, `MinimumWordLength` and the account-name check do not change.
