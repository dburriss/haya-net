# CRC

This document describes the components, responsibilities, and collaborators for a codebase.

## AdminPortal

### Responsibilities

|Responsibility|Component|
|---|---|
|Refunds an order on request of a customer|[RefundsPage](Admin/RefundsPage.cs)|
|Records what the support team does|[AuditLog](Shared/AuditLog.cs)|

### Collaborators

|Collaborator|Component|Description|
|---|---|---|
|Support Agent||[AI agent] LLM agent that helps the support team|
|StorefrontApi|[RefundsPage](Admin/RefundsPage.cs)||

## OrderWorker

### Responsibilities

|Responsibility|Component|
|---|---|
|Books a shipment for every placed order|[ShipmentBooker](Fulfilment/OrderWorker.cs)|

### Collaborators

|Collaborator|Component|Description|
|---|---|---|
|Parcel Carrier|[ShipmentBooker](Fulfilment/OrderWorker.cs)|Delivers parcels|

## StorefrontApi

### Responsibilities

|Responsibility|Component|
|---|---|
|Records what customers do|[AuditLog](Shared/AuditLog.cs)|
|Keeps a customer's basket|[BasketController](Storefront/BasketController.cs)|
|Turns a basket into a paid order|[CheckoutService](Storefront/CheckoutService.cs)|
|Prices a basket: discounts and delivery costs|[PricingRules](Storefront/PricingRules.cs)|

### Collaborators

|Collaborator|Component|Description|
|---|---|---|
|Shopper App|[BasketController](Storefront/BasketController.cs)|[Mobile app] iOS and Android app of the shop|
|Payment Provider|[CheckoutService](Storefront/CheckoutService.cs)|Charges cards|
|OrderWorker|[CheckoutService](Storefront/CheckoutService.cs)||
|Customer||Buys from the web shop|

### Noteworthy components

|Component|Description|
|---|---|
|[DiscountCodes](Storefront/DiscountCodes.cs)|A code that is applied twice is refunded twice: keep its rules in one place|

```mermaid
C4Context
title C4 System Diagram for Shop

Enterprise_Boundary(Enterprise, Enterprise, "The enterprise boundary") {
  System(user_support_agent, "Support Agent", "[AI agent] LLM agent that helps the support team")
  System(shop, "Shop", "The web shop: browsing, checkout, fulfilment and support")
}
System_Ext(user_shopper_app, "Shopper App", "[Mobile app] iOS and Android app of the shop")
Person_Ext(user_customer, "Customer", "Buys from the web shop")
System_Ext(carrier, "Carrier", "Delivers parcels")
System_Ext(payments, "Payments", "Charges cards")

Rel(user_support_agent, shop, "Looks up and refunds orders")
Rel(shop, carrier, "Book shipment")
Rel(shop, payments, "Charge card")
Rel(user_shopper_app, shop, "Edits the basket")
Rel(user_customer, shop, "Browses and buys")

```

```mermaid
C4Container
title C4 Container Diagram for Shop

System_Boundary(shop, "Shop") {
  Container(shop_admin_portal, "AdminPortal", "Razor Pages", "Lets the support team look up orders and refund them")
  Container(shop_order_worker, "OrderWorker", ".NET 10 / Worker Service", "Picks up placed orders and books their shipment")
  Container(shop_storefront_api, "StorefrontApi", ".NET 10 / ASP.NET Core", "Serves the web shop and the shopper app")
}
System_Ext(carrier, "Carrier", "Delivers parcels")
System_Ext(payments, "Payments", "Charges cards")
System(user_support_agent, "Support Agent", "[AI agent] LLM agent that helps the support team")
System_Ext(user_shopper_app, "Shopper App", "[Mobile app] iOS and Android app of the shop")
Person_Ext(user_customer, "Customer", "Buys from the web shop")

Rel(user_support_agent, shop_admin_portal, "Looks up and refunds orders", "MCP")
Rel(shop_admin_portal, shop_storefront_api, "Refund order", "HTTPS")
Rel(shop_order_worker, carrier, "Book shipment", "HTTPS")
Rel(user_shopper_app, shop_storefront_api, "Edits the basket")
Rel(shop_storefront_api, payments, "Charge card", "HTTPS")
Rel(shop_storefront_api, shop_order_worker, "Order placed", "AMQP")
Rel(user_customer, shop_storefront_api, "Browses and buys")

```
