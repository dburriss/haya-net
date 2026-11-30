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
| IDN-07 | How soon can someone ask for a second password reset email? | Not within 90 seconds of the previous one to the same address; the request is refused with a retry-after time | AuthApi/Reset.cs:26 | ResetThrottle.MinimumGap (checked in ResetThrottle.RetryAfter) |
| IDN-08 | Can a customer go back to a password they used before? | No, not any of the last five. A new password is compared against the five most recent stored hashes | AuthApi/Reset.cs:44 | PasswordHistory.Depth (applied in PasswordHistory.Recent) |
| IDN-09 | When does a sign-in from somewhere unusual get extra checks? | When the country differs from the previous successful sign-in and that sign-in was under 3 hours earlier, it scores High and a second factor is asked for | AuthApi/Risk.cs:18 | RiskScorer.ImpossibleTravelWindow (used in RiskScorer.Score) |
| IDN-10 | How long is a password reset link good for in production? | 20 minutes. The base appsettings says 60 and the code default is 30, but the production file overrides it | AuthApi/appsettings.Production.json:5 | Auth:PasswordReset:LinkLifetimeMinutes |
| IDN-11 | Is a second factor asked for in production? | Yes. `Features:StepUpChallenge` is false in the base appsettings and true in the production file | AuthApi/appsettings.Production.json:6 | Auth:Features:StepUpChallenge |
| IDN-12 | How many delivery addresses can a customer save? | Eight. Adding a ninth throws AddressLimitException (the `MaxPerCustomer` option says otherwise but is not read here) | ProfileApi/Addresses.cs:12 | AddressBook.Capacity (checked in AddressBook.Add) |
| IDN-13 | When is a closed account actually wiped? | 30 days after the closure request; until then it can be reactivated | ProfileApi/Closure.cs:17 | ClosureScheduler.ErasureGrace (used in ClosureScheduler.Schedule) |
| IDN-14 | What is the biggest profile picture accepted in production? | 3 MiB (3145728 bytes). The base appsettings allows 2 MiB and the code fallback is 1 MiB | ProfileApi/appsettings.Production.json:5 | Profile:Avatar:MaxBytes (enforced in AvatarGuard.Check) |
| IDN-15 | How long do spent login tokens linger in the database? | Expired refresh tokens are deleted once they are more than 7 days past expiry | UserDb/Maintenance.cs:9 | UserDbMaintenance.PurgeExpiredTokens |

## Hard-tier facts

Added for the code-level medium and hard tasks (`tasks-code-medium.yaml`, `tasks-code-hard.yaml`). Several are traps: same-named types in two apps, a production override, dead code, a stale README. Paths are relative to this system's folder.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| IDN-16 | How many profile fields can a customer edit themselves? | 6 (staff can edit 11) | ProfileApi/SelfService.cs:6 | EditableFields.ByCustomer |
| IDN-17 | A tagline breaks both length limits: which check rejects it? | `TaglinePolicy` (limit 120), because `ProfileTaglineEditor.Save` runs it before the form check (limit 80) | ProfileApi/Tagline.cs:8 (Save at :23) | TaglinePolicy.Enforce, TaglineFormCheck.Validate |
| IDN-18 | For how many seconds after sign-in can a customer on a trusted device change their email without the password? | 675: 5 min x 3 = 15 min, capped at 12 min, minus the 45 s transit allowance | AuthApi/ReauthWindow.cs:34 | ReauthWindow.For (via ActionGrace.Minutes, DeviceTrust.Multiplier, ReauthLimits) |
