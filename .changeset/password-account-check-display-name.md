---
"@collana-solutions/csag-blueprint-web": minor
---

Refuse a password that contains the first name or last name of the account

`BlueprintPasswordValidator` checks the display name of a `BlueprintUser` next to the email address and the user name. It splits the display name at white space, `.`, `_`, `-` and `+`. A password that contains a part of it, in any disguise that the check already handles, fails with the existing `ContainsAccountName` error and text. A part shorter than 4 characters after normalisation is ignored.

A user type that does not derive from `BlueprintUser` has no display name. For that type, the validator checks the email address and the user name only, as before. A display name that repeats the email address or the user name does not cause a second error.

An application that overrides `BlueprintUser.DisplayName` to build it from the first name and last name gets the check without more work.
