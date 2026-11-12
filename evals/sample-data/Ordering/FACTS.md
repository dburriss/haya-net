# Ordering facts

Planted facts for the code-question eval. File paths are relative to `evals/sample-data/Ordering/`.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| ORD-01 | How many different products can a customer put in one basket? | 40 distinct SKUs; error text "A basket holds at most 40 different products" | BasketApi/Validation.cs:5 | BasketLimits.MaxDistinctSkus (enforced in BasketRules.CanAdd, line 23) |
| ORD-02 | How many units of the same product can a customer add? | 12 per SKU, counting what is already in the basket | BasketApi/Validation.cs:6 | BasketLimits.MaxUnitsPerSku |
| ORD-03 | What happens to the basket when the pricing service is slow? | The gRPC call has an 800 ms deadline. On timeout the lines keep their previous price and are flagged `Stale = true`; the add still succeeds | BasketApi/BasketApi.cs:60 (deadline at :81) | BasketApi.PriceLines, PricingServiceClient.Deadline |
| ORD-04 | How long does an untouched basket live in the cache? | 72 hours, pushed out again on every write | BasketApi/BasketApi.cs:111 | BasketCacheClient.AbandonAfter (policy also in BasketCache/BasketCache.cs:27) |
| ORD-05 | At what fraud score is a checkout declined, and when is the customer challenged? | Score >= 0.85 declines; 0.60 up to 0.85 asks for step-up authentication (`NeedsStepUp`) | CheckoutApi/Domain.cs:26 | FraudPolicy.DeclineAt / ChallengeAt / Judge |
| ORD-06 | Are small orders fraud-scored? | No: orders below 1500 cents (15.00) skip the fraud check entirely | CheckoutApi/Domain.cs:28 | FraudPolicy.SkipScoringBelowCents, NeedsScoring |
| ORD-07 | Can a payment request be retried safely, and how often? | Up to 3 attempts on HTTP 502/503/504 with 200 ms then 400 ms backoff. The idempotency key `chk-{basketId}` is the same on every attempt, so a retry cannot double-charge | CheckoutApi/CheckoutApi.cs:77 (key at :85) | PaymentsApiClient.RequestPayment / Charge |
| ORD-08 | How is tax rounded on an order? | Per line, to 2 decimals, halves rounded up (`MidpointRounding.AwayFromZero`); the rounded line taxes are then summed, never rounded on the order total | OrderService/Pricing.cs:26 | PricingCalculator.TaxFor |
| ORD-09 | Until when can an order be cancelled? | Only while Placed or Paid. Once Dispatched or Delivered it cannot be cancelled (it can be returned instead) | OrderService/Domain.cs:30 | OrderStateMachine.CanCancel |
| ORD-10 | How does the service avoid creating two orders when a checkout request is retried? | `order_requests.request_key` (= `basket-{basketId}`) has a unique constraint and the insert is `on conflict do nothing`; a second attempt returns the first order and releases its stock hold | OrderService/OrderService.cs:99 (caller at OrderService.cs:42) | OrdersDbClient.Insert, OrderService.PlaceOrder |
| ORD-11 | How long is stock held while an order is being placed? | 15 minutes | OrderService/OrderService.cs:163 | StockReservationClient.HoldMinutes |
| ORD-12 | How are order events partitioned so a consumer sees them in order? | The message key is the order id, so all events of one order go to one partition | OrderService/OrderService.cs:147 | OrderEventsClient.PublishOrderPlaced (topic contract: OrderEvents/OrderEvents.cs:32) |
| ORD-13 | What does the read model do with an event type it does not know? | Ignores it (returns false) rather than failing, so new event types do not break the projector | OrderReadModel/Projection.cs:22 | OrderProjector.ToRow, OrderReadModel.Project |
| ORD-14 | When is the Kafka offset committed in the read model? | After the row is written to the view database, so a crash replays instead of losing the event | OrderReadModel/OrderReadModel.cs:42 | OrderReadModel.RunOnce |
| ORD-15 | How does the read model cope with replayed or out-of-order events? | The upsert only applies when the stored `last_event_offset` is lower than the event's | OrderReadModel/OrderReadModel.cs:94 | OrdersViewDbClient.Upsert (schema copy at OrdersViewDb/OrdersViewDb.cs:40) |
| ORD-16 | How long after delivery can a customer return an order? | 30 days | ReturnsApi/Domain.cs:24 | ReturnPolicy.WindowDays, WithinWindow |
| ORD-17 | How much of the money is refunded for an opened item? | 90 percent (10 percent handling fee, rounded down to the cent); faulty items and unopened ones are refunded in full | ReturnsApi/Domain.cs:31 | ReturnPolicy.RefundCents |
| ORD-18 | What if the legacy ERP is down when a return is accepted? | The failure is swallowed: the customer's refund stands and finance reconciles from the refund service | ReturnsApi/ReturnsApi.cs:43 | ReturnsApi.RequestReturn |
| ORD-19 | Which topic carries order events, and how many partitions? | `ordering.order-events.v1`, 12 partitions, 14 days retention | OrderEvents/OrderEvents.cs:21 | OrderEvents.Topic / Partitions / Retention |
