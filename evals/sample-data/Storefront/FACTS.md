# Storefront facts

Planted facts for the code-question eval. File paths are relative to `evals/sample-data/Storefront/`.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| STF-01 | After how long away is a shopper signed out? | A session idle for 30 minutes ends; a session older than 12 hours ends too, whatever it did in the meantime | WebShop/Domain.cs:9 | SessionPolicy.IdleTimeout / AbsoluteLimit, checked in SessionPolicy.IsExpired (line 17) |
| STF-02 | What is the most products a shopper can get on one page of results? | 48. A larger requested size is cut down to 48, and a page number above 50 is clamped to 50 | WebShop/Validation.cs:6 | PageRequest.MaxSize (applied in PageRequest.Create, line 12) |
| STF-03 | Does a one-letter search ever reach the search engine? | No. After trimming, a query shorter than 2 characters returns an empty page without calling SearchApi | WebShop/Validation.cs:17 | SearchQueryBuilder.MinLength (checked in SearchQueryBuilder.Build, line 24; WebShop.Search returns early at line 36) |
| STF-04 | How stale can the product list in the mobile app be? | At most five minutes: a category's summaries are reused until 5 minutes after they were stored | MobileBff/Domain.cs:21 | ProductSummaryCache.Ttl (checked in ProductSummaryCache.TryGet, line 27) |
| STF-05 | When does the mobile app ask for a new access token? | When the current token has 60 seconds or less left, before a request is sent | MobileBff/Domain.cs:46 | TokenSession.RefreshWithin (used by TokenSession.NeedsRefresh, line 51; MobileBff.EnsureFresh, line 43) |
| STF-06 | How many banners can one placement show at a time? | Five. Banners are ordered by priority, then by start date, and the rest are dropped | ContentCms/Domain.cs:12 | BannerScheduler.MaxPerPlacement (applied in BannerScheduler.Live, line 19) |
| STF-07 | How long after an editor saves a banner does the storefront show it? | Up to 90 seconds: a cached placement is reused until it is 90 seconds old | ContentCms/Domain.cs:26 | BannerCache.Ttl (checked in BannerCache.TryGet) |
| STF-08 | Can a banner be saved with an end date earlier than its start date? | No. The `banners` table has a check constraint that `ends_at` is after `starts_at` | ContentDb/ContentDb.cs:32 | ContentDb.Migrations (migration 1, create banners) |
| STF-09 | What is the most of one product a shopper can put on a single basket line? | Ten. More than 10 is rejected with "At most 10 per line" | WebShop/Validators.cs:19 | BasketLineValidator.MaxQuantityPerLine (checked in BasketLineValidator.Validate) |
| STF-10 | What does a payment method reference have to look like before checkout accepts it? | It starts with `pm_` and is exactly 27 characters long | WebShop/Validators.cs:52 | PaymentTokenValidator.ExactLength (with Prefix, line 51; checked in Validate, line 57) |
| STF-11 | How long does the web shop wait for the catalogue service in production? | 6 seconds. appsettings.json sets 4, the Production file overrides it with 6; the 10 in WebShopOptions is only the fallback | WebShop/appsettings.Production.json:4 | WebShop:Catalog:TimeoutSeconds (WebShopOptions.Catalog) |
| STF-12 | How many times and how fast is a failing upstream call tried again? | Up to 3 attempts; the wait doubles from 200 ms and is never longer than 2 seconds | WebShop/Resilience.cs:9 | RetryRunner.DelayBefore (values from RetryOptions, WebShop/Options.cs:30) |
| STF-13 | What is the oldest mobile app build the backend still serves? | 4.3.0: appsettings.json raises the minimum above the 4.2.0 floor in code. Older builds get HTTP 426 | MobileBff/appsettings.json:4 | MobileBff:MinimumAppVersion (applied in AppVersionGate.Check, MobileBff/AppVersions.cs:35) |
| STF-14 | How many things can the app queue up while the phone is offline? | 20 actions; further ones are refused until the queue is replayed | MobileBff/Offline.cs:14 | OfflineActionQueue.TryEnqueue (limit MobileBffOptions.OfflineQueueLimit, MobileBff/Options.cs:10) |
| STF-15 | When are promotional notifications held back by default? | Between 22:00 and 08:00. Order updates are never held back | MobileBff/Push.cs:21 | PushScheduler.Default (applied in PushScheduler.MayNotifyNow) |
| STF-16 | How big may an uploaded banner image be in the content tool? | 10 MiB: appsettings.json overrides the 5 MiB default in MediaOptions | ContentCms/appsettings.json:6 | ContentCms:Media:MaxUploadBytes (checked in ImageUploadRules.Check) |
| STF-17 | Can an editor put a landing page live without a second person looking at it? | Not in production: appsettings.Production.json turns RequireApproval on, so a draft must pass review first. In development it is off | ContentCms/appsettings.Production.json:5 | ContentCms:Publishing:RequireApproval (enforced in PublishingWorkflow.CanMove, ContentCms/Workflow.cs:24) |

## Hard-tier facts

Added for the code-level medium and hard tasks (`tasks-code-medium.yaml`, `tasks-code-hard.yaml`). Several are traps: same-named types in two apps, a production override, dead code, a stale README. Paths are relative to this system's folder.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| STF-18 | How many earlier versions of a published page does the content store keep? | 25 (drafts are kept 60 days) | ContentDb/Retention.cs:6 | RevisionRetention.KeepRevisions |
| STF-19 | What is the most products `ProductPager` lets a mobile page hold? | 40 (60 is checked first, then `UpstreamPaging.Clamp` limits it to 40), but `ProductPager` is never called, so it is only the decoy for CAT-69, whose answer is 48 | MobileBff/Paging.cs:15 (rule at :6) | UpstreamPaging.MaxPerCall, ProductPager.SizeToFetch |
| STF-20 | For how many seconds at most can a visitor still see the previous version of a landing page after it was published? | 177: only the origin is purged, so the edge keeps the old copy for its longest age (120 s + 10% jitter = 132 s) plus the 45 s revalidation window | ContentCms/PublishStaleness.cs:25 | VisitorStaleness.AfterPublish (via StaleWindow.WorstCase, PublishPurge.Targets, EdgeCacheRule.LongestAge, RevalidationRule.Window) |
