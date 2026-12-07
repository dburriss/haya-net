// Loads the example classes so the example can be run and type-checked.
import * as admin from "./admin/admin-portal.ts";
import * as refunds from "./admin/refunds-page.ts";
import * as worker from "./fulfilment/order-worker.ts";
import * as audit from "./shared/audit-log.ts";
import * as basket from "./storefront/basket-controller.ts";
import * as checkout from "./storefront/checkout-service.ts";
import * as pricing from "./storefront/pricing-rules.ts";
import * as storefront from "./storefront/storefront-api.ts";

console.log(`Exported classes: ${[admin, refunds, worker, audit, basket, checkout, pricing, storefront].flatMap((m) => Object.keys(m)).join(", ")}`);
