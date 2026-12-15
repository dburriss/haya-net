# Ordering facts

Planted facts for the code-question eval. File paths are relative to `evals/sample-data/Ordering/`.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| ORD-01 | How many different products can a customer put in one basket? | 40 distinct SKUs; error text "A basket holds at most 40 different products" | BasketApi/Validation.cs:5 | BasketLimits.MaxDistinctSkus (enforced in BasketRules.CanAdd, line 23) |
| ORD-02 | How many units of the same product can a customer add? | 12 per SKU, counting what is already in the basket | BasketApi/Validation.cs:6 | BasketLimits.MaxUnitsPerSku |
| ORD-03 | What happens to the basket when the pricing service is slow? | The gRPC call has an 800 ms deadline. On timeout the lines keep their previous price and are flagged `Stale = true`; the add still succeeds | BasketApi/BasketApi.cs:65 (deadline at :86) | BasketApi.PriceLines, PricingServiceClient.Deadline |
| ORD-04 | How long does an untouched basket live in the cache? | 72 hours, pushed out again on every write | BasketApi/BasketApi.cs:116 | BasketCacheClient.AbandonAfter (policy also in BasketCache/BasketCache.cs:28) |
| ORD-05 | At what fraud score is a checkout declined, and when is the customer challenged? | Score >= 0.85 declines; 0.60 up to 0.85 asks for step-up authentication (`NeedsStepUp`) | CheckoutApi/Domain.cs:26 | FraudPolicy.DeclineAt / ChallengeAt / Judge |
| ORD-06 | Are small orders fraud-scored? | No: orders below 1500 cents (15.00) skip the fraud check entirely | CheckoutApi/Domain.cs:28 | FraudPolicy.SkipScoringBelowCents, NeedsScoring |
| ORD-07 | Can a payment request be retried safely, and how often? | Up to 3 attempts on HTTP 502/503/504 with 200 ms then 400 ms backoff. The idempotency key `chk-{basketId}` is the same on every attempt, so a retry cannot double-charge | CheckoutApi/CheckoutApi.cs:80 (key at :88) | PaymentsApiClient.RequestPayment / Charge |
| ORD-08 | How is tax rounded on an order? | Per line, to 2 decimals, halves rounded up (`MidpointRounding.AwayFromZero`); the rounded line taxes are then summed, never rounded on the order total | OrderService/Pricing.cs:28 | PricingCalculator.TaxFor |
| ORD-09 | Until when can an order be cancelled? | Only while Placed or Paid. Once Dispatched or Delivered it cannot be cancelled (it can be returned instead) | OrderService/Domain.cs:21 | OrderStateMachine.CanCancel |
| ORD-10 | How does the service avoid creating two orders when a checkout request is retried? | `order_requests.request_key` (= `basket-{basketId}`) has a unique constraint and the insert is `on conflict do nothing`; a second attempt returns the first order and releases its stock hold | OrderService/OrderService.cs:115 (caller at OrderService.cs:43) | OrdersDbClient.Insert, OrderService.PlaceOrder |
| ORD-11 | How long is stock held while an order is being placed? | 15 minutes | OrderService/OrderService.cs:181 | StockReservationClient.HoldMinutes |
| ORD-12 | How are order events partitioned so a consumer sees them in order? | The message key is the order id, so all events of one order go to one partition | OrderService/OrderService.cs:164 | OrderEventsClient.PublishOrderPlaced (topic contract: OrderEvents/OrderEvents.cs:33) |
| ORD-13 | What does the read model do with an event type it does not know? | Ignores it (returns false) rather than failing, so new event types do not break the projector | OrderReadModel/Projection.cs:22 | OrderProjector.ToRow, OrderReadModel.Project |
| ORD-14 | When is the Kafka offset committed in the read model? | After the row is written to the view database, so a crash replays instead of losing the event | OrderReadModel/OrderReadModel.cs:43 | OrderReadModel.RunOnce |
| ORD-15 | How does the read model cope with replayed or out-of-order events? | The upsert only applies when the stored `last_event_offset` is lower than the event's | OrderReadModel/OrderReadModel.cs:95 | OrdersViewDbClient.Upsert (schema copy at OrdersViewDb/OrdersViewDb.cs:41) |
| ORD-16 | How long after delivery can a customer return an order? | 30 days | ReturnsApi/Domain.cs:24 | ReturnPolicy.WindowDays, WithinWindow |
| ORD-17 | How much of the money is refunded for an opened item? | 90 percent (10 percent handling fee, rounded down to the cent); faulty items and unopened ones are refunded in full | ReturnsApi/Domain.cs:31 | ReturnPolicy.RefundCents |
| ORD-18 | What if the legacy ERP is down when a return is accepted? | The failure is swallowed: the customer's refund stands and finance reconciles from the refund service | ReturnsApi/ReturnsApi.cs:44 | ReturnsApi.RequestReturn |
| ORD-19 | Which topic carries order events, and how many partitions? | `ordering.order-events.v1`, 12 partitions, 14 days retention | OrderEvents/OrderEvents.cs:22 | OrderEvents.Topic / Partitions / Retention |
| ORD-20 | How old can a price shown in the basket get before it is looked up again? | 5 minutes | BasketApi/Options.cs:59 | PriceFreshnessPolicy.MaxAge / NeedsRefresh |
| ORD-21 | Is a guest's basket merged into their account basket when they log in? | Not in production: `Basket:Features:MergeGuestBasket` is false in `appsettings.Production.json` (the code default and dev config are true) | BasketApi/appsettings.Production.json:6 | FeatureFlags.MergeGuestBasket, GuestBasketMerger.Merge |
| ORD-22 | What is the biggest promotion discount a basket can get? | Never more than 35 percent (hard ceiling in code); the configured `CeilingPercent` can only lower it: 30 in dev config, 25 in production | BasketApi/Options.cs:67 (config at appsettings.Production.json:5) | DiscountPolicy.HardCeilingPercent / Clamp |
| ORD-23 | What is the smallest basket that may go to checkout in production? | 7.50 (dev config 5.00; the code default is 0) | BasketApi/appsettings.Production.json:4 | BasketOptions.MinimumOrderValue, MinimumValueRule.CanCheckout |
| ORD-24 | How long can a card token be held before it can no longer be used to pay? | 10 minutes after the browser obtained it | CheckoutApi/Options.cs:54 | TokenLifetimePolicy.Lifetime / IsExpired |
| ORD-25 | How long does checkout wait for the payment provider in production? | 12 seconds (`Checkout:Payments:TimeoutSeconds` in the production file; dev config 8; code default 5) | CheckoutApi/appsettings.Production.json:4 | PaymentsOptions.TimeoutSeconds, CheckoutSettings.PaymentTimeout |
| ORD-26 | How many times can a customer retry the bank challenge? | 2 attempts, then the checkout is closed | CheckoutApi/Options.cs:62 | StepUpPolicy.MaxAttempts / CanTryAgain |
| ORD-27 | What stops a double click on the pay button from running two checkouts? | A second submit for the same basket within 20 seconds is refused by an in-memory guard | CheckoutApi/Options.cs:72 (window at :33) | SubmissionGuard.TryEnter, GuardOptions.DuplicateWindowSeconds |
| ORD-28 | What does a customer-facing order number look like? | `SH-{yyyyMM}-{sequence:D6}`, e.g. SH-202611-000042; the sequence restarts every month | OrderService/Options.cs:44 | OrderNumberFormat.Format |
| ORD-29 | After how long is an unpaid order dropped? | 48 hours (a constant in code; the `Sweep:UnpaidAfterHours` setting exists in config but is not what the policy checks) | OrderService/Options.cs:57 | UnpaidOrderPolicy.PaymentGrace / IsAbandoned |
| ORD-30 | How many orders can one customer place in a day in production? | 15 (dev config 25, code default 10) | OrderService/appsettings.Production.json:5 | LimitOptions.MaxOrdersPerCustomerPerDay, DailyOrderLimit.Allows |
| ORD-31 | Which orders are held for a person to look at before picking starts? | Totals above 250000 cents (2500.00), or more than 60 lines; production config raises the amount to 500000 | OrderService/Options.cs:69 (default at :12, production at appsettings.Production.json:3) | ReviewPolicy.NeedsManualReview, OrderServiceOptions.ManualReviewAboveCents |
| ORD-32 | When does the read model give up on an event that keeps failing? | After 5 failures (or the configured retry count if higher) the event is parked | OrderReadModel/Options.cs:43 | PoisonEventPolicy.MaxAttempts / ShouldPark |
| ORD-33 | Which Kafka consumer group does the read model use in production? | `ordering-readmodel-v3` (dev uses `-v2`) | OrderReadModel/appsettings.Production.json:4 | ProjectorOptions.GroupId |
| ORD-34 | When is the read model reported as stuck? | Lag of 10000 offsets or more (25000 in production), or any lag with no progress for 90 seconds | OrderReadModel/Operations.cs:22 | LagProbe.Evaluate, LagOptions |
| ORD-35 | Which returned goods go straight back on sale? | Only unopened items returned because of a changed mind or a wrong item; faulty ones are scrapped, everything else is inspected first | ReturnsApi/Options.cs:44 | RestockPolicy.Decide |
| ORD-36 | How many returns can a customer have open at once in production? | 5 (dev config 3, code default 5) | ReturnsApi/appsettings.Production.json:4 | ReturnsOptions.MaxOpenPerCustomer, OpenReturnsLimit.CanOpenAnother |
| ORD-37 | When is the original shipping cost refunded on a return? | Only when the shop caused it: faulty or wrong item | ReturnsApi/Options.cs:63 | ShippingRefundRule.ShippingToRefund |
| ORD-38 | What does a promotion code have to look like to be accepted? | 6 to 12 letters or digits after spaces and dashes are removed, case insensitive | BasketApi/ValueObjects.cs:78 | PromoCode.TryParse |
| ORD-39 | From what order value is delivery free? | From 5000 cents (50.00) of goods; below that the fee depends on the country (3.95 NL, 4.95 BE, 5.95 DE, 9.95 elsewhere) | CheckoutApi/Pricing.cs:6 | ShippingFeeTable.FeeFor / FreeShippingFromCents |
| ORD-40 | Is there an extra charge for paying with a particular card? | Amex adds 1.5 percent; Visa and Mastercard add nothing; other brands 0.5 percent | CheckoutApi/Pricing.cs:26 | SurchargeCalculator.Rates |
| ORD-41 | Until what time of day does a paid order still go out the same day? | Orders paid at 16:00 or later are treated as next day for the delivery estimate | OrderService/Policies.cs:50 | DeliveryEstimator.PickCutoffHour / For |
| ORD-42 | Can an order that was only placed (not yet paid) be refunded? | No: a refund needs a captured payment and an order that has moved past Placed | OrderService/Policies.cs:17 | PaymentRules.CanRefund |
| ORD-43 | How big are the chunks when events are replayed after a fix? | 2000 offsets per chunk, never beyond the live consumer's offset | OrderReadModel/Replay.cs:19 | ReplayPlanner.ChunkSize / Plan |
| ORD-44 | Can the stored checkpoint of the read model move backwards? | No: the upsert only applies when the new committed offset is higher | OrderReadModel/Repositories.cs:77 | CheckpointStore.Save |
| ORD-45 | When is a customer flagged as sending back too much? | More than 6 returns in 90 days, or (with 5 or more orders) more than 40 percent of orders returned | ReturnsApi/Abuse.cs:7 | SerialReturnerCheck.NeedsReview |
| ORD-46 | On which day is the return deadline never allowed to fall? | Sunday: a deadline on a Sunday moves to Monday | ReturnsApi/Domain2.cs:72 | ReturnWindowCalendar.ClosedDays / Deadline |

## Hard-tier facts

Added for the code-level medium and hard tasks (`tasks-code-medium.yaml`, `tasks-code-hard.yaml`). Several are traps: same-named types in two apps, a production override, dead code, a stale README. Paths are relative to this system's folder.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| ORD-47 | How many attempts does the checkout make against OrderService? | 2 (ReturnsApi has a same-named `OrderServiceClientPolicy` with 4) | CheckoutApi/ClientPolicy.cs:6 | OrderServiceClientPolicy.MaxAttempts |
| ORD-48 | How many attempts does the returns app make against OrderService? | 4 | ReturnsApi/ClientPolicy.cs:6 | OrderServiceClientPolicy.MaxAttempts |
| ORD-49 | How many alternative payment methods does checkout offer in production? | 4 (applepay, googlepay, paypal, ideal): a JSON array in the production file replaces the base one (3) and the code default (2) | CheckoutApi/appsettings.Production.json:13 (base :15 in appsettings.json, default Wallets.cs:10) | AlternativeMethodOptions.AlternativeMethods |
| ORD-50 | Which inspection lane receives a 15 kg fragile parcel worth exactly 600 euros? | `BulkLane`: the high-value arm needs strictly more than 60000 cents, the bulk arm is `>=` 15000 g and comes before the fragile arm | ReturnsApi/InspectionRouting.cs:41 | BulkLane (chosen by InspectionRouting.LaneFor, ValueTiers.PremiumCents, BulkRules.MinGrams) |
