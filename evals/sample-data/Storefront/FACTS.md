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
