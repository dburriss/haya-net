# CRC

This document describes the components, responsibilities, and collaborators for a codebase.

## PaymentsApi

### Responsibilities

|Responsibility|Component|
|---|---|
|Handles order processing|[CreditCardPaymentUsecase](HayaEcomm.cs)|
|Refunds an order|[PaymentsController](HayaEcomm.cs)|
|Checks out a cart|[CustomerPayment](HayaEcomm.cs)|

### Collaborators

|Collaborator|Component|Description|
|---|---|---|
|Customer|[CustomerPayment](HayaEcomm.cs)|Pays for the items in their cart|
|Checkout|[PaymentsController](HayaEcomm.cs)|Handles cart checkout for a customer|
|Support Agent|[PaymentsController](HayaEcomm.cs)|[AI agent] LLM agent that helps the support team|
|Visa Payment Provider|[VisaPaymentService](HayaEcomm.cs)|Handles payment processing of Visa cards|
|Shipping Service|[ShippingService](HayaEcomm.cs)|Handles shipping of orders|
|Shopper App|[CustomerPayment](HayaEcomm.cs)|[Mobile app] iOS and Android app of the shop|
|ReceiptWorker|[PaymentEvents](HayaEcomm.cs)||
|Payment Events|[PaymentEventPublisher](HayaEcomm.cs)||

### Noteworthy components

|Component|Description|
|---|---|
|[PaymentLedger](HayaEcomm.cs)|The ledger every order's payment is written to|

## ReceiptWorker

### Responsibilities

|Responsibility|Component|
|---|---|
|Records each payment for the receipt|[ReceiptRecorder](HayaEcomm.cs)|
|Sends a receipt for each paid order|[ReceiptSender](../Example.Worker/Worker.cs)|
|Turns each completed payment into a receipt to send|[PaymentCompletedListener](../Example.Worker/Worker.cs)|
|Keeps an audit trail of payments|[PaymentAuditListener](../Example.Worker/Worker.cs)|

### Collaborators

|Collaborator|Component|Description|
|---|---|---|
|Email Provider|[ReceiptSender](../Example.Worker/Worker.cs)|Delivers email to customers|
|Payment Events|[PaymentCompletedListener](../Example.Worker/Worker.cs), [PaymentAuditListener](../Example.Worker/Worker.cs)||

```mermaid
C4Context
title C4 System Diagram for Ordering

Enterprise_Boundary(Enterprise, Enterprise, "The enterprise boundary") {
  System(user_support_agent, "Support Agent", "[AI agent] LLM agent that helps the support team")
  System(web_shop, "WebShop", "Handles cart checkout for a customer")
  System(shipping, "Shipping", "Handles shipping of orders")
  System(ordering, "Ordering", "Takes customer orders and gets them paid")
}
Person_Ext(user_customer, "Customer", "Pays for the items in their cart")
System_Ext(user_shopper_app, "Shopper App", "[Mobile app] iOS and Android app of the shop")
System_Ext(visa, "VISA", "The card network that authorises and settles card payments")
System_Ext(email, "Email", "Delivers transactional email on behalf of the shop")

Rel(web_shop, ordering, "Request payment")
Rel(ordering, visa, "Process payment")
Rel(ordering, shipping, "Ship order")
Rel(user_customer, ordering, "Uses the payments API")
Rel(user_support_agent, ordering, "Refunds an order")
Rel(user_customer, ordering, "Pays for an order")
Rel(user_shopper_app, ordering, "Checks out a cart")
Rel(ordering, email, "Send receipt")

```

```mermaid
C4Container
title C4 Container Diagram for Ordering

System_Boundary(ordering, "Ordering") {
  Container(ordering_payments_api, "PaymentsApi", ".NET 10 / ASP.NET Core", "Handles processing payment for a shopping cart")
  Container(ordering_receipt_worker, "ReceiptWorker", ".NET 10 / Worker Service", "Sends a receipt once an order is paid")
  Container(ordering_payment_events, "Payment Events", "MQTT broker", "")
}
System(web_shop, "WebShop", "Handles cart checkout for a customer")
System_Ext(visa, "VISA", "The card network that authorises and settles card payments")
System(shipping, "Shipping", "Handles shipping of orders")
System_Ext(email, "Email", "Delivers transactional email on behalf of the shop")
Person_Ext(user_customer, "Customer", "Pays for the items in their cart")
System(user_support_agent, "Support Agent", "[AI agent] LLM agent that helps the support team")
System_Ext(user_shopper_app, "Shopper App", "[Mobile app] iOS and Android app of the shop")

Rel(user_customer, ordering_payments_api, "Uses the payments API")
Rel(web_shop, ordering_payments_api, "Request payment", "HTTPS")
Rel(user_support_agent, ordering_payments_api, "Refunds an order", "MCP")
Rel(ordering_payments_api, visa, "Process payment", "HTTPS")
Rel(ordering_payments_api, shipping, "Ship order", "MQTT")
Rel(user_customer, ordering_payments_api, "Pays for an order")
Rel(user_shopper_app, ordering_payments_api, "Checks out a cart")
Rel(ordering_payments_api, ordering_receipt_worker, "Payment completed", "MQTT")
Rel(ordering_payments_api, ordering_payment_events, "PaymentCompleted", "MQTT")
Rel(ordering_receipt_worker, email, "Send receipt", "SMTP")
Rel(ordering_payment_events, ordering_receipt_worker, "PaymentCompleted", "MQTT")

```
