# Notifications facts

Planted facts for the code-question eval. File paths are relative to `evals/sample-data/Notifications/`.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| NTF-01 | How long does the gateway wait between tries when SendGrid is busy, and how many tries in total? | Four attempts in total (the first plus three retries) on 429, 500, 502, 503 or 504. The wait starts at 500 ms and doubles after each busy answer (500 ms, 1 s, 2 s). Any other failure status gives up at once | EmailGateway/EmailGateway.cs:60 (attempts), :76 (busy check), :84 (backoff) | SendGridClient.Deliver, SendGridClient.BackoffFor |
| NTF-02 | If the same email request arrives twice within a day, is the customer emailed twice? What if the first attempt failed? | No. The second arrival is answered `Duplicate` and SendGrid is not called. The window is 24 hours from the first accepted claim. If the provider gives up, the request id is released so a resubmission goes through | EmailGateway/EmailGateway.cs:21 (window), :33 (claim), :45 (release); EmailGateway/Domain.cs:41 (TryClaim) | EmailGateway._recentRequests, DeduplicationWindow.TryClaim, DeduplicationWindow.Release |
| NTF-03 | Will the gateway email an address that bounced earlier? | No. Hard-bounced and complaint addresses sit on a suppression list (matched case-insensitively). A request to one returns `Suppressed` and SendGrid is never called | EmailGateway/EmailGateway.cs:30 (check); EmailGateway/Domain.cs:76 (Contains) | EmailGateway.Send, SuppressionList.Contains |
| NTF-04 | What time of night are marketing texts held, and whose clock decides? | Promotional texts are held from 21:00 until 08:00 on the recipient's clock (the request's time zone, default Europe/Amsterdam) and come back as `Deferred` with `NotBefore`. Transactional texts are never held | SmsGateway/SmsGateway.cs:32 (check); SmsGateway/Domain.cs:12-13 (window), :18 (Covers) | QuietHours.Covers, QuietHours.Start, QuietHours.End, SmsGateway.Send |
| NTF-05 | How many promotional texts can one phone number receive in a day? | Two in any rolling 24 hours; a third is `Throttled`. Transactional texts do not count towards the limit | SmsGateway/SmsGateway.cs:20 (cap), :35 (take); SmsGateway/Domain.cs:36 (TryTake) | SmsGateway._promotionalCap, FrequencyCap.TryTake |
| NTF-06 | What is the longest text body the gateway will accept? | 459 characters after trimming: three concatenated GSM-7 segments. Longer bodies are rejected before the quiet hours or the frequency cap are looked at | SmsGateway/Validation.cs:6 (MaxBodyLength), :16 (check) | SmsRequestValidator.MaxBodyLength, SmsRequestValidator.Validate |
| NTF-07 | Which replies from a customer stop their promotional texts? | STOP, STOPALL, UNSUBSCRIBE, AFMELDEN and STOPPEN, in any letter case, after trimming | SmsGateway/Segments.cs:32 | OptOut.Keywords, OptOut.IsOptOutReply |
| NTF-08 | How many characters fit in one text segment when the body has an emoji or other non-GSM character? | 70 for a single segment and 67 per segment once it is split; plain GSM-7 text allows 160 and 153 | SmsGateway/Segments.cs:12 | SegmentCounter.UnicodeSingle, SegmentCounter.UnicodeConcatenated (line 13) |
| NTF-09 | How long does a held promotional text stay in the queue in production before it is thrown away? | 12 hours. appsettings.json and the code default say 6 | SmsGateway/appsettings.Production.json:6 | DeferralOptions.ExpireAfterHours, DeferredTextQueue.DropExpired |
| NTF-10 | What quiet hours does the operator status page show? | 22:00 to 07:30, from appsettings.json. These values are only displayed; the window that is enforced is the one in QuietHours (see NTF-04) | SmsGateway/appsettings.json:5 | SmsOptions.QuietHoursStart, SmsOptions.QuietHoursEnd |
| NTF-11 | How much attachment data can one email carry in production? | 6 MB in total. appsettings.json says 10 and the code falls back to 7 MiB only when the setting is 0 or less | EmailGateway/appsettings.Production.json:6 | AttachmentOptions.MaxTotalMegabytes, AttachmentPolicy.MaxTotalBytes |
| NTF-12 | How many times may a mailbox answer "full" before we stop writing to it in production? | 4 soft bounces within the window (14 days); hard bounces and complaints suppress at once. The code constant 3 within 7 days is a fallback for a setting of 0 or less | EmailGateway/appsettings.Production.json:7 | BounceOptions.SoftBounceLimit, BounceTracker.ShouldSuppress (line 25) |
| NTF-13 | Which address do customers reply to on production emails? | `service@shop.example`. The code leaves ReplyTo empty and appsettings.json sets it to null | EmailGateway/appsettings.Production.json:5 | EmailOptions.ReplyTo (Email:ReplyTo) |

## Hard-tier facts

Added for the code-level medium and hard tasks (`tasks-code-medium.yaml`, `tasks-code-hard.yaml`). Several are traps: same-named types in two apps, a production override, dead code, a stale README. Paths are relative to this system's folder.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| NTF-14 | Which app caps a sender at 120 messages a minute? | SmsGateway (EmailGateway has a same-named `SendRateCap` of 600) | SmsGateway/SendRate.cs:6 | SendRateCap.PerMinute |
| NTF-15 | How many messages a minute may one sender address send? | 600 (decoy for NTF-14) | EmailGateway/SendRate.cs:6 | SendRateCap.PerMinute |
| NTF-16 | Which step handles a text that failed 3 times with an unreachable carrier and is exactly 90 minutes old? | `SwitchSender`: `ExpireStale` needs more than 90 minutes, `SwitchSender` needs `>=` half of the failure budget (6 / 2 = 3) and comes before `RetryLater` in `FailureLadder.Order` | SmsGateway/FailureLadder.cs:49 | SwitchSender.Handles (chosen by FailureLadder.Next) |
