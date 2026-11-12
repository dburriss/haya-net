# Identity facts

Planted facts for the code-question eval. File paths are relative to `evals/sample-data/Identity/`.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| IDN-01 | What stops someone guessing passwords against one account? | Five wrong passwords within 15 minutes lock that email address for 15 minutes; the count is per email, and a successful sign-in clears it | AuthApi/Domain.cs:60 | LoginAttemptTracker.MaxFailures (enforced in LoginAttemptTracker.RecordFailure, line 77) |
| IDN-02 | Can a password include the customer's name? | Not the part of the email before the @ when it is three or more characters. The match ignores case | AuthApi/Validation.cs:23 | PasswordPolicy.Check |
| IDN-03 | How long does a customer stay signed in without typing the password again? | Refresh tokens last 14 days and rotate on every use. Presenting a used refresh token ends every session in its family | AuthApi/Domain.cs:17 | TokenIssuer.RefreshLifetime (reuse detection in AuthApi.Refresh, line 51) |
| IDN-04 | What is the longest display name a customer can set? | 40 characters, and only letters, digits, spaces, apostrophes and hyphens are allowed | ProfileApi/Validation.cs:7 | ProfileRules.MaxDisplayNameLength (checked in ProfileRules.Validate, line 17) |
| IDN-05 | What happens when two devices save the profile at the same time? | The save built on an older version is refused with a conflict. The version is checked before the write, and the update is also conditional on it in SQL | ProfileApi/ProfileApi.cs:33 | ProfileApi.Update (SQL in UserDbClient.SaveProfile, line 61) |
| IDN-06 | Can two accounts exist with the same email address in different capitals? | No. A unique index on `lower(email)` covers live accounts, that is rows whose `deleted_at` is null | UserDb/UserDb.cs:30 | UserDb.Migrations (migration 1, create users) |
