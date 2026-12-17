# Polar payment

**Status:** Not built. This is the call sequence. The application still records Cash only.

This application calculates the invoice (plan, extras, and discount). Polar collects that one total. Plan create does not create a Polar product, and a plan edit does not change a Polar price.

One one-time product is reused for every Polar invoice. Its catalog price is only a default. Each checkout and each order sends this invoice’s amount and leaves the catalog price as it is.

Settings live under `Payment:Polar` in `Backend/WebApi/appsettings.json`:

| Key | Use |
|---|---|
| `BaseUrl` | `https://sandbox-api.polar.sh` or `https://api.polar.sh` |
| `AccessToken` | Organization access token. Sent only from the server. |
| `WebhookSecret` | Verifies `order.paid`. |
| `ProductId` | The one reusable one-time product. Orders reject a recurring product. |

Every call uses:

```http
Authorization: Bearer <AccessToken>
Polar-Version: 2026-10
Content-Type: application/json
```

Do not send `organization_id`. An organization token rejects it.

Amounts are integers in the currency’s smallest unit. 1,000.00 PKR is `100000`. 8,500.00 PKR is `850000`. The same applies to USD and AED. A total of 0 is marked Paid here and does not call Polar.

## 1. Customer, once per organization

Create the Polar customer the first time this organization pays with Polar. `external_id` is this organization’s id.

`POST {BaseUrl}/v1/customers/`

```json
{
  "email": "owner@example.com",
  "name": "Organization name",
  "external_id": "<organization id>",
  "billing_address": { "country": "PK" }
}
```

Store the returned Polar customer id on the organization. A later call can load the same customer without creating another one:

`GET {BaseUrl}/v1/customers/external/{organization id}`

Off-session charging needs a billing address on that customer. The country is the organization’s billing country.

## 2. Choose checkout or off-session

`GET {BaseUrl}/v1/customers/{customer id}/payment-methods`

- No saved card, and the invoice total is above 0: checkout (section 3). This is the first payment.
- A saved card exists: off-session (section 4). Renewal, extras, and a later plan change use this. They do not open checkout again.
- A trial invoice that is not due yet is not charged. When it is due, the same choice applies.

## 3. Checkout (first card)

`POST {BaseUrl}/v1/checkouts/`

The checkout `amount` field is ignored on a fixed-price product. The invoice total is sent as an ad-hoc fixed price for this session only. That price is not a new product, and it does not change `ProductId`.

```json
{
  "products": ["<ProductId>"],
  "customer_id": "<polar customer id>",
  "currency": "pkr",
  "success_url": "https://<admin>/organizations/<organization id>?checkout_id={CHECKOUT_ID}",
  "return_url": "https://<admin>/organizations/<organization id>",
  "metadata": {
    "invoice_id": "<billing invoice id>"
  },
  "prices": {
    "<ProductId>": [
      {
        "amount_type": "fixed",
        "price_currency": "pkr",
        "price_amount": 100000
      }
    ]
  }
}
```

`100000` is the example for a 1,000.00 PKR invoice. Replace `price_amount`, `price_currency`, and `currency` with this invoice’s total and the region currency.

Redirect the browser to the returned `url`. The session expires in 24 hours, so create a new session each time the user pays. Store the checkout id on the invoice.

Returning to `success_url` does not mark the invoice Paid. Section 5 does that.

## 4. Off-session (saved card)

Create a draft. This call does not charge the card.

`POST {BaseUrl}/v1/orders/`

```json
{
  "customer_id": "<polar customer id>",
  "product_id": "<ProductId>",
  "currency": "pkr",
  "amount": 850000,
  "description": "Invoice <number>: plan 10000 PKR, discount 1500 PKR",
  "metadata": {
    "invoice_id": "<billing invoice id>"
  }
}
```

`amount` overrides the product price for this order only. `850000` is 8,500.00 PKR (10,000 minus a 1,500 discount already applied by this application). Put the lines in `description` and `metadata`. An order has one amount, not two Polar line items.

The response is a draft (`status` is `draft`, `paid` is false). Store the order id, then charge the default saved card:

`POST {BaseUrl}/v1/orders/{order id}/finalize`

```json
{}
```

Send `payment_method_id` only when a card other than the customer’s default must be charged. It must belong to that customer.

| Result | What it means |
|---|---|
| `status` `paid` | The card was charged. Still wait for `order.paid` before granting access, so a retried call cannot apply the payment twice. |
| Card declined, or no card | The order stays `draft`. The invoice stays unpaid. |
| `PaymentActionRequired` | The customer must authenticate. Send them to `https://sandbox.polar.sh/<org-slug>/portal/orders/<order id>/pay` (sandbox) or `https://polar.sh/<org-slug>/portal/orders/<order id>/pay` (live). |
| `403` and the organization is not enabled for off-session charges | Polar has not turned on off-session charges for this organization. Checkout still works. |
| `412` | The order is no longer a draft. Do not finalize it again. |

The organization must have off-session charges enabled. This is a Polar preview flag.

## 5. Webhook

Polar calls this application. The browser return does not.

Subscribe the endpoint to `order.paid`. Verify the signature with `Payment:Polar:WebhookSecret` (Standard Webhooks: `webhook-id`, `webhook-timestamp`, `webhook-signature`). Store `webhook-id`. A repeated delivery does nothing the second time.

Read `metadata.invoice_id` and the Polar order id.

| Invoice | After a verified `order.paid` |
|---|---|
| First or plan change | Invoice Paid. Subscription Active. |
| Renewal | Invoice Paid. Subscription Active, and the period moves forward. |
| Extras | Invoice Paid. Those extras become Active. The period does not move. |

Create the local payment with the Polar order id as the external reference. A failed or abandoned checkout leaves the invoice unpaid. The existing unpaid-invoice job still expires it on the due date.

`order.refunded` is recorded later. It is not part of taking the payment.

## What this flow does not do

- It does not create a Polar product per plan, per checkout, or per invoice.
- It does not edit the product’s catalog price when a plan price changes. The next checkout or order sends the new total.
- It does not send plan and extras as two charged lines. Both are inside the one total this application calculated.
- It does not let Polar renew the subscription. This application decides the next amount and creates the next order.
