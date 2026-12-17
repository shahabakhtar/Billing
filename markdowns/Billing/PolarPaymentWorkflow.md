# Polar Payment Workflow

**Status:** Not built. The application records Cash only today.
**API reference:** `markdowns/Billing/PolarPayment.md` — exact call sequences, field names and amounts.

This file covers every business case: when to call Polar, what billing does with the result, and what happens when things go wrong. The API call sequences are in `PolarPayment.md`; this file says *when* and *why* those calls are made.

---

## Settings

```
Payment:Polar:BaseUrl          https://sandbox-api.polar.sh  (or https://api.polar.sh)
Payment:Polar:AccessToken      Organization access token — server-side only, never sent to the browser
Payment:Polar:WebhookSecret    Verifies order.paid — from the Polar dashboard
Payment:Polar:ProductId        The one reusable one-time product id — created once in the Polar dashboard
Payment:Polar:OrgSlug          The Polar organization slug — used in 3DS portal URLs
```

No `Payment:Polar` section → Polar is not configured → all Polar paths fall back to Cash.

---

## Shared rules (apply to every case)

- **Amount = 0**: mark the invoice Paid and the subscription Active immediately. Do not call Polar.
- **Customer, once per organization**: create a Polar customer on the first Polar interaction and store its id on the organization (`OrganizationGatewayCustomer` table, `GatewayId = Polar`). Every later call uses that id. If the customer already exists in Polar (`external_id` lookup), load it rather than creating a new one.
- **Checkout vs off-session**: check whether the organization has a saved Polar payment method (`GET /v1/customers/{id}/payment-methods`). No saved card → email with Pay link (checkout on demand). Saved card → off-session (silent charge). No Polar customer yet → email with Pay link.
- **Invoice kinds that can be paid by Polar**: First, Renewal, PlanChange, Extras. Manual invoices are Cash only.
- **Cash recording still works**: an admin can always record a Cash payment on any Open invoice, even when the organization has a saved Polar card. The two paths are independent.
- **Webhook is authoritative**: the customer landing on the success page does not mark the invoice Paid. Only a verified `order.paid` webhook does. This prevents double-activation on retried calls.
- **Idempotency**: store the Polar webhook id (`webhook-id` header). A repeated delivery of the same `webhook-id` is ignored.
- **Issued invoices are never changed**: if the invoice was issued at Polar's price and the gateway is later disabled, the invoice stays at that price and gateway. The customer can still pay it at Polar, or an admin can cancel and reissue it at Cash.
- **Payment page** (`GET /pay/{invoiceId}`): public, no login required. The invoice UUID (122 bits of entropy) is the only protection — no signed token. Shows invoice details and a Pay now button if Open; shows status message if already Paid, Expired, or Cancelled. Clicking Pay now creates a Polar checkout session at that moment and redirects the customer to Polar's hosted page.
- **Success page** (`GET /payment/success`): public, no login required. Shows "Payment confirmed — thank you." Invoice and organization name passed as query params for display only. No API call needed — the webhook already activated the subscription.

---

## Case 1: First invoice — no trial

The organization was just created. Its subscription is Pending. The invoice is due in 7 days.

| Step | Who | What |
|---|---|---|
| 1 | Billing | Invoice is issued. Creates a Polar customer if none exists |
| 2 | Billing | Emails the owner: plan name, invoice number, amount, due date, and a **Pay now** button linking to `/pay/{invoiceId}` |
| 3 | Customer | Clicks Pay now in the email → lands on `/pay/{invoiceId}` |
| 4 | Customer | Sees invoice details (organization, plan, amount, due date) and clicks **Pay now** |
| 5 | Billing | At that moment, calls `POST /v1/checkouts/` with `customer_id`, the invoice total, `metadata.invoice_id`, `success_url = /payment/success` |
| 6 | Browser | Redirects to Polar's hosted payment page |
| 7 | Customer | Enters card details and pays |
| 8 | Polar | Fires `order.paid` webhook |
| 9 | Billing | Verifies signature, saves `BillingInvoicePayment` Succeeded with Polar order id, saves Polar `customer_id` on the organization |
| 10 | Billing | Invoice → Paid. Subscription → Active. Cycle starts on payment date |
| 11 | Customer | Lands on `/payment/success` — "Payment confirmed, thank you." |

**Admin resend:** the organization page shows a **Resend payment email** button on any Open Polar invoice. Clicking it sends the same email again (no new Polar call — the link goes to our own `/pay/{invoiceId}` page which creates the session on demand).

**If the customer does not pay before the due date:** the daily job expires the invoice and cancels the subscription, same as Cash. The `/pay/{invoiceId}` page then shows "This invoice has expired."

---

## Case 2: First invoice — with trial

The subscription starts Trialing. The invoice is due on the trial end date.

Billing sends the **same invoice email at issuance** (same as Case 1) — the customer knows payment is coming and has the Pay link ready. No charge happens during the trial.

When the trial end date arrives, the daily job checks the invoice:

- **No saved card** (usual — first time paying): the invoice is already emailed and the Pay link is live. The customer can pay any time before the due date. No new email is sent automatically — the admin can resend if needed.
- **Saved card** (customer previously paid a different subscription with Polar): off-session charge, same as Case 3 (renewal).

The trial end date and the invoice due date are always the same (T43b). Extending the due date also extends the trial.

---

## Case 3: Renewal invoice — saved card (off-session)

The subscription's cycle ends. The daily renewal job issues a renewal invoice.

| Step | Who | What |
|---|---|---|
| 1 | Renewal job | Issues the renewal invoice at Polar's price (the first enabled online gateway in the region's checkout order) |
| 2 | Billing | Checks whether the organization has a saved Polar card |
| 3a | **Saved card exists** | Calls `POST /v1/orders/` with `customer_id`, `ProductId`, the invoice total, `description` (invoice number and line summary), `metadata.invoice_id` |
| 4a | Billing | Calls `POST /v1/orders/{id}/finalize` |
| 5a | **200 Paid** | Saves `BillingInvoicePayment` Succeeded. Waits for `order.paid` webhook before activating |
| 5b | **402 PaymentFailed** | Saves `BillingInvoicePayment` Failed. Invoice stays Open. Emails customer the same invoice email with Pay now link (same as Case 1 step 2) |
| 5c | **402 PaymentActionRequired** | Saves `BillingInvoicePayment` Pending. Emails customer "your bank requires authentication — click here" (Polar portal URL for the specific order) |
| 5d | **403 OffSessionChargesNotEnabled** | Polar flag not enabled. Logs a warning. Falls back: emails customer the invoice email with Pay now link |
| 3b | **No saved card** | Issues invoice at Cash price instead. Emails customer a Cash payment instruction |

**If not paid by the due date:** the daily job expires the invoice and cancels the subscription (Grace → Cancelled), same as Cash.

---

## Case 4: Renewal invoice — no saved card (fallback to Cash)

The organization was always on Cash, or was restarted without having paid by Polar before.

The renewal job issues the invoice at **Cash price** (no Polar price to use). No Polar call is made. The admin records Cash payment manually when it arrives.

If the region has no active Polar gateway, this is the only path. The invoice page shows "Online payment is unavailable — contact us to pay by bank transfer."

---

## Case 5: Plan-change invoice

The admin or customer chose a new plan. The old subscription was cancelled immediately. A new subscription was created Pending with a PlanChange invoice.

The PlanChange invoice amount already has the unused-days credit deducted. If that brings it to 0 → Case 9.

**Payment flow:**
- When the PlanChange invoice is created, billing emails the owner the same invoice email with a Pay now link to `/pay/{invoiceId}`.
- The customer clicks Pay now → our page → clicks Pay now → checkout session created → Polar → webhook → Active.
- Admin can resend the email from the organization page.
- A saved card is **not** auto-charged for PlanChange invoices. Auto-charge at creation is a later improvement.

**If not paid by the 7-day due date:** same as any invoice — expired and subscription cancelled.

---

## Case 6: Extras invoice (T44 — not built yet)

A customer buys extra seats or features mid-cycle. A prorated Extras invoice is created.

Same as Case 5 (PlanChange): admin or customer initiates. Saved card can be charged manually. The renewal job does not auto-charge an Extras invoice.

When the `order.paid` webhook arrives:
- Invoice → Paid.
- Those extras become Active (their `EffectiveFrom` = payment date).
- The subscription period does **not** move.

---

## Case 7: Subscription cancelled before the checkout completes

The customer started a checkout session but did not pay. Meanwhile:
- The due date passed → the daily job expired the invoice and cancelled the subscription.

When the customer eventually pays on Polar's page:
- Polar fires `order.paid`.
- Billing receives it, looks up the invoice by `ExternalPaymentId`.
- **The invoice is Expired and the subscription is Cancelled.** Billing records the payment but does **not** reactivate the subscription.
- The payment goes to `CustomerBalanceEntry` and is flagged for an admin to handle (refund or restart).

> This matches the roadmap's rule: "a payment that still arrives after cancellation goes to the customer's balance and is flagged for an admin."

---

## Case 8: Plan switched off between checkout creation and payment

The admin switches off the plan after the customer started a Polar checkout but before they paid.

- Polar fires `order.paid`.
- Billing receives it. Checks whether the subscription's plan is still active.
- **Plan is switched off**: marks `BillingInvoicePayment` Failed ("Plan switched off"). Tells Polar to refund the charge (refund API call — not built in Part 1). Payment goes to `CustomerBalanceEntry`.

> Roadmap rule: "online payments in progress are marked Failed ('Plan switched off') and the gateway is told not to collect, once gateways are integrated."

---

## Case 9: Invoice total is 0 (full credit)

The plan-change credit covered the entire new invoice amount.

- Billing marks the invoice Paid immediately (no Polar call).
- Subscription → Active.
- No `BillingInvoicePayment` row is created (or one is created with gateway = none and amount = 0, for the audit trail — TBD).

---

## Case 10: Gateway disabled after a checkout was started

The admin disables Polar in the region after the customer started a checkout session.

- The checkout session was created with a live Polar URL — it still works.
- If the customer pays, Polar fires `order.paid`.
- Billing processes it normally. Roadmap rule: "gateway confirmations are always processed — a payment started before a gateway was disabled is still completed."

---

## Case 11: 3DS / SCA required at off-session renewal

Polar returns `PaymentActionRequired` when the customer's bank requires strong customer authentication.

| Step | What billing does |
|---|---|
| 1 | Saves `BillingInvoicePayment` Pending |
| 2 | Emails the customer: "Your bank requires you to confirm this payment. Click here to complete it." Link: `https://polar.sh/<OrgSlug>/portal/orders/<order id>/pay` (live) or `https://sandbox.polar.sh/<OrgSlug>/portal/orders/<order id>/pay` (sandbox) |
| 3 | Customer authenticates on the Polar portal |
| 4 | Polar fires `order.paid` |
| 5 | Billing processes it: `BillingInvoicePayment` → Succeeded. Invoice → Paid. Subscription → Active |

If the customer does not authenticate before the invoice due date, the daily job expires the invoice and cancels the subscription.

---

## Case 12: Off-session charges not enabled by Polar

Polar has not turned on the `off_session_charges_enabled` preview flag for this organization.

- `POST /v1/orders/{id}/finalize` returns 403 `OffSessionChargesNotEnabled`.
- Billing logs a warning (no exception, non-fatal).
- The invoice stays Open. Billing emails the customer a checkout link (falls back to Case 3 step 3b).

**To fix this permanently:** contact Polar and ask them to enable off-session charges for the organization.

---

## Webhook processing — all cases

Polar POSTs to `POST /api/webhooks/polar`.

| Step | What billing does |
|---|---|
| 1 | Reads `webhook-id`, `webhook-timestamp`, `webhook-signature` headers |
| 2 | Verifies the signature using `Payment:Polar:WebhookSecret` (Standard Webhooks HMAC-SHA256) |
| 3 | Checks `webhook-id` against stored webhook ids. Duplicate → 200, do nothing |
| 4 | Stores `webhook-id` |
| 5 | Reads `type` |

| Event | Action |
|---|---|
| `order.paid` | Find invoice by `metadata.invoice_id`. If Paid → ignore (idempotent). Otherwise record payment and activate (see per-case rules above) |
| `order.refunded` | Record the refund on the payment row. Flag for admin. No automatic reversal of the subscription (manual process) |
| `dispute.created` | Write a `BillingWebhookEvent` row (gateway=Polar, type=dispute.created, invoice id from `metadata.invoice_id` if present). Flag the organization for admin review — no automated action taken |
| Anything else | 200, ignore |

Always return 200. Polar retries on non-200. Returning 200 on a duplicate or unrecognised event prevents infinite retries.

---

## Refunds

Polar can refund an order from its dashboard. Billing receives `order.refunded`.

- The local `BillingInvoicePayment` is updated with a `RefundedAt` timestamp and `RefundedAmount`.
- The subscription is **not** automatically cancelled. An admin reviews and decides: cancel the subscription, restart it, or leave it.
- The refunded amount is recorded in `CustomerBalanceEntry` for the audit trail.

Billing-initiated refunds (admin clicks "Refund" in the admin portal) are **not in scope for T50**. Added to the later list.

---

## Card management

**Saving a card:** happens automatically when the customer completes their first Polar checkout. Polar stores the card; billing stores the Polar `customer_id`.

**Updating a card:** the customer uses Polar's customer portal (`https://polar.sh/<OrgSlug>/portal`). Billing does not need to do anything — the next off-session charge uses whichever card is set as default in Polar.

**Admin-visible saved card status:** an admin can see whether the organization has a saved Polar card (yes/no, card brand and last 4 digits) via `GET /v1/customers/{id}/payment-methods`. Shown on the organization page — **not in scope for T50 Part 1**.

---

## Currencies

Polar's payment processor is Stripe, which supports many currencies. However, Polar itself may not support all currencies (the roadmap flags this as a known gap: "gateways do not list supported currencies yet").

- Amounts are always in the **smallest unit** of the invoice's currency (PKR 1,000.00 → `100000`; USD 85.00 → `8500`).
- If a currency is not supported by Polar, the checkout or order call returns an error. Billing should catch this, log it, and fall back to Cash + an admin notification.
- Currency support per gateway is a later task.

---

## What is NOT in this flow

| Not included | Where it goes |
|---|---|
| Stripe integration | A later task after Polar is live. Same pattern, different API. |
| Customer-facing billing portal | The customer pays via admin-initiated checkout for now |
| Admin "Charge saved card" button for PlanChange / Extras invoices | Part 2 or a later task |
| Billing-initiated refunds | Later task |
| Admin card status view on the organization page | Later task |
| Auto-charge at PlanChange invoice creation | Later improvement |
| Retry logic on card decline (auto-retry daily) | Later — email once and wait for now |
| Gateway currency validation | Later task |
| `order.refunded` full reversal flow | Later task |

---

## Build order

### Part 1 — Email + pay page + checkout + webhook (no off-session flag needed)

1. `OrganizationGatewayCustomer` table and migration.
2. `IPolarClient` interface and `PolarClient` HTTP implementation (customer create/get, checkout create).
3. Invoice email: sent at issuance for any Polar invoice — plan name, invoice number, amount, due date, Pay now button linking to `/pay/{invoiceId}`.
4. Public payment page (`GET /pay/{invoiceId}`): loads invoice details with no auth. Shows Pay now button if Open; shows status message if Paid/Expired/Cancelled. Clicking Pay now calls billing's checkout endpoint.
5. `POST /api/invoices/{id}/checkout` (public, no auth): creates Polar customer if needed, creates checkout session, returns `url`. Rate-limited.
6. Public success page (`GET /payment/success`): "Payment confirmed — thank you." Invoice and org name from query params.
7. Webhook endpoint (`POST /api/webhooks/polar`): signature verification, idempotency, `order.paid` → invoice Paid + subscription Active for all invoice kinds.
8. Admin organization page: **Resend payment email** button on any Open Polar invoice (uses `create_invoices` permission).
9. Integration tests: invoice email sent at issuance, checkout session created on Pay now, `order.paid` activates subscription, duplicate webhook ignored, expired invoice on `order.paid` goes to balance, pay page shows correct status.
10. Full backend and frontend test suites pass.

### Part 2 — Off-session renewal (needs `off_session_charges_enabled` from Polar)

1. `PolarClient`: add order create and finalize calls, payment-methods list.
2. Renewal job: after issuing a renewal invoice, attempt off-session charge if the organization has a saved Polar card.
3. Handle 402 PaymentFailed, 402 PaymentActionRequired (email with 3DS link), 403 OffSessionChargesNotEnabled (fall back to Cash email).
4. Integration tests: successful off-session renewal, card declined (invoice stays Open), 3DS required (Pending payment saved, email sent), flag not enabled (falls back gracefully).
5. Full suites pass.

### Prerequisites before Part 1

- [ ] One one-time product created in Polar sandbox dashboard. `ProductId` saved in `appsettings.Development.json`.
- [ ] Sandbox API key and webhook secret in `appsettings.Development.json` (never committed).
- [ ] Webhook endpoint registered in Polar sandbox dashboard, subscribed to `order.paid`, `order.refunded` and `dispute.created`.
- [ ] `Payment:Polar:OrgSlug` set in config (for 3DS portal URLs in Part 2).
- [ ] Polar org has `off_session_charges_enabled` flag enabled — **required for Part 2 only**.
