# Catalog facts

Planted facts for the code-question eval. File paths are relative to `evals/sample-data/Catalog/`.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| CAT-01 | How many products can a category listing return at once? | 48 at most; a larger requested size is silently cut down to 48, and no size means 24 | CatalogApi/Domain.cs:27 | Paging.Ceiling / Clamp (used in CatalogApi.ListCategory) |
| CAT-02 | When does the catalog say a product is almost sold out? | Two units are always held back as safety stock; with 5 or fewer sellable units left (so 7 or fewer on hand) it shows `LowStock`, with none left `OutOfStock` | CatalogApi/Query.cs:24 | AvailabilityService.SafetyStock / RunningLow / Classify |
| CAT-03 | What does the catalog show when the warehouse is slow or down? | The stock call gives up after 400 ms and the products are listed as `Unconfirmed`; the page still renders | CatalogApi/CatalogApi.cs:110 (fallback at Query.cs:36) | StockLevelsClient.Patience, AvailabilityService.For |
| CAT-04 | Why is a product missing from a category page but reachable by its id? | A product without a price from the pricing service is filtered out of listings; GetProduct returns it with a null price | CatalogApi/CatalogApi.cs:45 | CatalogApi.ListCategory |
| CAT-05 | What is the biggest discount a promotion can give? | 40 percent off the base price; a higher promotion value is clamped | PricingService/Calculator.cs:6 | DiscountPolicy.Ceiling / Percent, PriceCalculator.Calculate |
| CAT-06 | How long can a customer see an old price after a rule changed? | Up to 90 seconds: the pricing service keeps the loaded rules that long before asking again | PricingService/PricingService.cs:21 | PricingService.Freshness, CurrentRules |
| CAT-07 | How many products can be priced in one call? | 100 skus; more is rejected with an error. Skus without an active base price are left out of the answer | PricingService/PricingService.cs:22 | PricingService.MaxSkusPerRequest, PriceBasket |
| CAT-08 | Can two promotions run on the same product at the same time? | No: two rules of the same kind for one sku with overlapping validity are refused; a base price and one promotion may overlap | PricingRules/Rule.cs:23 | RuleChecks.Collides (called from PricingRules.Add) |
| CAT-09 | Are tomorrow's prices already available today? | Yes: the rules call also returns rules that start within the next 24 hours | PricingRules/PricingRules.cs:20 | PricingRules.LookAhead, Rules |
| CAT-10 | How many words of a search are used? | The first 8 words, lowercased; the rest is dropped | SearchApi/Query.cs:5 | QueryShape.Terms, QueryNormalizer.Normalize |
| CAT-11 | How far can a customer page through search results? | The first 1000 hits only (50 pages of 20); page 51 throws an out-of-range error. A query under 2 characters returns nothing without calling the index | SearchApi/Query.cs:14 | ResultWindow.Depth / LastPage (checked in SearchApi.Search, line 27) |
| CAT-12 | What happens when a search finds nothing? | It is run once more, tolerating typos (fuzziness 2), before an empty result is returned | SearchApi/SearchApi.cs:33 | SearchApi.Search, QueryShape.Typo |
| CAT-13 | How much of a product description is searchable? | Only the first 200 characters, next to name, brand and category | SearchIndexer/Indexing.cs:17 | IndexDocument.BodyBudget, From |
| CAT-14 | How does the indexer treat a Kafka message that has a key but no value? | As a removal of that sku from the index, the same as a `Discontinued` change | SearchIndexer/Indexing.cs:31 | ChangeReader.Read, IsRemoval |
| CAT-15 | What image width do you get when you ask for 500 pixels? | 960: the width is snapped up to the next step of 120/240/480/960/1600; anything above 960 gets 1600 | ImageService/Variants.cs:5 | WidthLadder.Steps, Snap (used in ImageService.Resize) |
| CAT-16 | Does the image service enlarge small pictures? | No: the width never goes above the original's own width | ImageService/ImageService.cs:35 | ImageService.Resize |
| CAT-17 | Which images are compressed harder? | Widths of 240 or less (thumbnails) are encoded at quality 60, everything bigger at 82 | ImageService/Variants.cs:12 | QualityBands.Thumbnail / Full / For |
| CAT-18 | When does an import give up on a supplier file? | When more than 5 percent of its lines cannot be parsed (wrong cell count, no name, price zero or less); nothing is written | ProductImporter/Feed.cs:10 | FeedBatch.Slack, WithinTolerance |
| CAT-19 | Which supplier price changes are not applied automatically? | A new price more than 50 percent above or below the stored one is held back and counted as `Held` | ProductImporter/Domain.cs:13 | PriceCheck.ImplausibleJump, Plausible |
| CAT-20 | How do supplier codes end up in the catalog? | Trimmed, upper-cased and prefixed with `SUP-` unless they already carry it | ProductImporter/Feed.cs:47 | SupplierSku.Normalize |
| CAT-21 | What is the largest supplier file accepted? | 25 MB; larger or empty files and files whose first line is not the expected column header are refused | SupplierFeed/Inbox.cs:14 | FeedGate.MaxBytes, Check |
| CAT-22 | How does the service notice that the supplier sent the same file twice? | A SHA-256 of the content with Windows line endings normalised; a file already in the inbox is ignored without error | SupplierFeed/Inbox.cs:34 | Fingerprint.Of (checked in SupplierFeed.Receive) |
| CAT-23 | How long are received supplier files kept? | 14 days, purged on every receive | SupplierFeed/Inbox.cs:41 | Inbox.KeepFor, Purge |
| CAT-24 | Which reviews need moderation? | Reviews whose text contains a link (`http://`, `https://` or `www.`) are `Held`; all others are approved straight away | ReviewsApi/Rules.cs:31 | ReviewRules.Moderate |
| CAT-25 | Can a customer change a review? | Within 14 days of writing it the new review replaces the old one; after that they get "already reviewed" | ReviewsApi/Rules.cs:15 | ReviewRules.EditWindow, StillEditable (used in ReviewsApi.AddReview) |
| CAT-26 | Why is a new product's average rating not simply the mean of its reviews? | The mean is smoothed with 5 imaginary reviews of 3.5, rounded to one decimal | ReviewsApi/Domain.cs:23 | RatingSummary.PriorWeight / PriorMean / Of |
| CAT-27 | How long do discontinued products stay in the product database? | 30 days after `discontinuedAt`, then a TTL index deletes them | CatalogDb/CatalogDb.cs:28 | CatalogDb.Indexes (ttl_products_discontinued) |
| CAT-28 | How does a consumer of the product changes topic learn a product was removed? | A message keyed by the sku with no value; the topic is compacted and the removal marker is kept for 24 hours | CatalogEvents/CatalogEvents.cs:25 | CatalogEvents.TombstoneKeep, CleanupPolicy |
| CAT-29 | How long do generated image sizes live in the bucket? | 90 days, then S3 expires them; originals never expire | ImageStore/ImageStore.cs:26 | ImageStore.Lifecycle |
| CAT-30 | What stops a customer reviewing the same product twice at the database level? | A unique compound index on (sku, customerId) | ReviewsDb/ReviewsDb.cs:25 | ReviewsDb.Indexes (ux_reviews_sku_customer) |
| CAT-31 | How long can a customer be shown a stale product from the catalog in production? | Up to 1 minute: the per-instance product cache TTL is 1 minute in production (5 minutes in the base settings and in code) | CatalogApi/appsettings.Production.json:10 | ProductCacheOptions.Ttl (ProductCache.Set) |
| CAT-32 | What order does a category page use when the requested sort is not one the shop knows? | The configured default, newest first (createdAt descending); an unknown sort is not an error | CatalogApi/Sorting.cs:24 | SortSpec.Resolve, BrowseOptions.DefaultSort |
| CAT-33 | For how long may a browser reuse a product response in production? | 60 seconds (120 in the base settings and in code), plus a 600 second stale-while-revalidate window | CatalogApi/appsettings.Production.json:14 | HttpCachingOptions.MaxAgeSeconds, ProductMapper.CacheControl |
| CAT-34 | How many products does the "you may also like" carousel hold? | 24, but the feature flag `catalog.related-products` is on only in production | CatalogApi/Options.cs:28 | RelatedProductsOptions.Count, CatalogFlags.IsOn |
| CAT-35 | How are prices rounded when they are converted to another currency? | To 2 decimals with banker's rounding (midpoint to the nearest even digit), not away from zero | PricingService/Currency.cs:14 | CurrencyConverter.Convert |
| CAT-36 | How long does the pricing service take at most to answer a basket call in production? | 800 ms (1500 ms in the base settings) | PricingService/appsettings.Production.json:4 | GrpcHostOptions.RequestTimeoutMs |
| CAT-37 | Are prices still served when the rules service cannot be reached? | Yes, from the last loaded rules, for 15 minutes by default (30 minutes in production); after that the call fails with `RulesUnavailableException` | PricingService/Options.cs:12 | RuleSourceOptions.StaleGrace, ResilientRuleSource.Fetch (config: appsettings.Production.json:8) |
| CAT-38 | How long can a sale run? | At most 31 days; a longer promotion is refused | PricingRules/Policy.cs:9 | PromotionPolicy.Problem, RuleLimitsOptions.LongestPromotion |
| CAT-39 | How long are rules that have ended kept? | 45 days after they ended, then a background sweeper deletes them | PricingRules/Options.cs:26 | SweeperOptions.ExpiredRetention, ExpiredRuleSweeper.SweepOnce |
| CAT-40 | How many rules can merchandising upload in one file? | 250 (the configured value; the default in code is 500) | PricingRules/appsettings.json:8 | RuleLimitsOptions.MaxRulesPerBatch, BatchLoader.Parse |
| CAT-41 | Which search result pages are cached? | Only the first page of a query, for 45 seconds | SearchApi/ResultCache.cs:8 | ResultCache.Eligible, ResultCacheOptions.Ttl |
| CAT-42 | What else is looked for when a customer searches for "telly"? | `tv`: customer words are expanded with the catalog's spelling through a synonym table | SearchApi/Synonyms.cs:8 | SynonymMap.Expand |
| CAT-43 | From how many typed characters does the search box suggest completions? | 3 (the configured value; the default in code is 2) | SearchApi/appsettings.json:13 | SuggestOptions.MinPrefix, SuggestionBook.For |
| CAT-44 | What happens to a product change that keeps failing in the indexer? | After the configured number of deliveries (5; 3 in production) it is parked as a dead letter instead of blocking the partition | SearchIndexer/DeadLetter.cs:17 | PoisonTracker.Failed, DeadLetterOptions.MaxDeliveries |
| CAT-45 | How many documents does the indexer write in one bulk request in production? | 1000 (250 in the base settings, 500 in code) | SearchIndexer/appsettings.Production.json:7 | BulkOptions.BatchSize |
| CAT-46 | Which language handling is applied to product names in the index? | The Dutch analyzer (stemming) on name and text; the brand uses the standard analyzer | SearchIndexer/IndexSettings.cs:12 | IndexSettings.Mapping |
| CAT-47 | Which image format does a client get that sends no Accept header? | JPEG; AVIF is preferred when accepted, then WebP | ImageService/Formats.cs:15 | FormatNegotiation.Choose |
| CAT-48 | What is the largest original picture accepted in production? | 8 MB (12 MB in the base settings and in code) | ImageService/appsettings.Production.json:7 | ImageLimitsOptions.MaxOriginalMegabytes, ImageRequestRules.OriginalAcceptable |
| CAT-49 | How big is the blurred preview shown while a product picture loads? | 16 pixels wide, encoded at quality 30 | ImageService/Options.cs:34 | PlaceholderOptions.Width / Quality, PlaceholderMaker.Make |
| CAT-50 | When is the supplier file reported as missing? | When nothing has arrived by 05:30 UTC on a delivery day (Sundays are skipped; Saturdays too in production) | SupplierFeed/Options.cs:23 | ScheduleOptions.ExpectedBy, DeliveryWatch.Check |
| CAT-51 | How long are refused supplier files kept in production? | 60 days on the quarantine shelf (30 in the base settings and in code) | SupplierFeed/appsettings.Production.json:8 | QuarantineOptions.KeepDays, QuarantineShelf.Clear |
| CAT-52 | What happens to a supplier file that is not valid UTF-8? | It is read as Latin-1 (Windows-1252 style text) instead of being refused | SupplierFeed/Decoding.cs:16 | FeedText.Decode |
| CAT-53 | Which category does an imported product get when the supplier's category is not in the translation table? | `uncategorised` | ProductImporter/Categories.cs:20 | CategoryMap.Translate / Fallback |
| CAT-54 | How long does an implausible supplier price wait for a person? | 7 days, then it is dropped and the next feed decides again | ProductImporter/Options.cs:17 | HoldOptions.ReviewWindow, HoldQueue.DropStale |
| CAT-55 | How long can an imported product name be in production? | 100 characters; longer names are cut (120 in the base settings and in code) | ProductImporter/appsettings.Production.json:8 | ImportOptions.MaxNameLength, NameCleaner.Clean |
| CAT-56 | When does a review float to the top of a product's reviews? | When it has 10 or more helpful votes; the rest follow newest first | ReviewsApi/Ordering.cs:8 | DisplayOptions.PinAfterHelpfulVotes, ReviewOrdering.Arrange |
| CAT-57 | How many reviews may one customer submit per day in production? | 3 (5 in the base settings and in code), and at most 2 in any hour | ReviewsApi/appsettings.Production.json:4 | RateLimitOptions.PerDay / PerHour, SubmissionThrottle.TryAllow |
| CAT-58 | How much of a long review is shown before "read more"? | The first 300 characters plus an ellipsis (240 in production) | ReviewsApi/Mapping.cs:15 | DisplayOptions.SnippetLength, ReviewMapper.ToCard |
| CAT-59 | What is the longest product name the database accepts? | 160 characters, enforced by the collection's schema validator | CatalogDb/Validator.cs:15 | ProductSchema.Document |
| CAT-60 | How durable is a review write in production? | Acknowledged by the primary only (write concern 1), not by a majority | ReviewsDb/Deployment.cs:8 | Deployment.Production |
| CAT-61 | How long are parked product changes kept on the dead-letter topic? | 14 days | CatalogEvents/Contract.cs:28 | TopicConfigs.DeadLetter (retention.ms) |
| CAT-62 | Which web origin may upload to the image bucket from a browser? | Only the admin site (https://admin.shop.example); the shop site may read only | ImageStore/Policies.cs:19 | Cors.Rules |

## Hard-tier facts

Added for the code-level medium and hard tasks (`tasks-code-medium.yaml`, `tasks-code-hard.yaml`). Several are traps: same-named types in two apps, a production override, dead code, a stale README. Paths are relative to this system's folder.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| CAT-63 | How many rows may a supplier file have for the product importer? | 50000 (SupplierFeed has a same-named `MaxRows` of 20000) | ProductImporter/FileLimits.cs:6 | ImportFileLimits.MaxRows |
| CAT-64 | How many rows may a feed file have for the supplier feed? | 20000 (decoy for CAT-63) | SupplierFeed/FileLimits.cs:6 | FeedFileLimits.MaxRows |
| CAT-65 | On what date does the supplier feed stop accepting files? | 2027-03-31 | SupplierFeed/Sunset.cs:6 | SunsetPlan.SwitchOffOn |
| CAT-66 | On what date do scheduled imports stop? | 2027-06-30 | ProductImporter/Sunset.cs:6 | SunsetPlan.SwitchOffOn |
| CAT-67 | When does the reviews pilot end? | 2027-01-31 (an experiment end date, not a switch-off of a deprecated app: decoy for CAT-65 and CAT-66) | ReviewsApi/Experiment.cs:6 | ExperimentWindow.EndsOn |
| CAT-68 | How many product index fields are searchable, stored, not facets and boosted at 2 or more? | 7 (fields without a boost use `RankingDefaults.FieldBoost` = 2; `Ranked(2)` alone returns 11 because it ignores stored and facet) | SearchIndexer/FieldMap.cs:16 | ProductFieldMap.Fields, IndexedField.EffectiveBoost |
| CAT-69 | What is the most products one catalog page can contain in a response to a mobile app? | 48: MobileBff asks CatalogApi for 50 (`MobileBff/MobileBff.cs:27`) and CatalogApi clamps the page to `Paging.Ceiling` = 48 (it may hold fewer when a product has no price). The limits 60 and 40 in `MobileBff/Paging.cs` belong to `ProductPager`, which nothing calls: decoy (STF-19) | CatalogApi/Domain.cs:27 | Paging.Ceiling, Paging.Clamp |
