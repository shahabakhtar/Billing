# 14 — External product linking

**Status:** Paused  
**Depends on:** 10, 13  
**Blocks:** none

Do this last. Payments do not wait on it.

## Goal

Optional later link from a local price to a product that already exists in Stripe or Polar.

Until this step, checkout does not create or require those products. Step 10 opens an instant checkout for the amount calculated at that moment. The user pays that amount on the gateway page. Suite360 owns renewals and opens a new checkout each period.

## What stays paused

- Do not create a Stripe or Polar product when a plan or price is saved.
- Do not roll back plan create when a gateway call fails.
- Leave `BillingPlanPriceGateway.ExternalProductId` and `ExternalPriceId` empty.
- Gateway rows may stay `Pending`.

## When this step starts

Only if a gateway must bill from its own stored product instead of an amount passed at checkout.

1. Create or match the external product and price.
2. Store the ids on `BillingPlanPriceGateway`.
3. Later checkouts for that price can reuse those ids.

A failed link must not delete the local plan. The catalog in Suite360 remains the source of truth.
