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
