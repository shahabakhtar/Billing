# 11 — Frontend

**Status:** Not started  
**Depends on:** 06, 08, 09  
**Blocks:** none

## Goal

Two surfaces in `web/`: the platform plan wizard (matches the Add pricing plan mockups) and the tenant billing page. The API remains the gate.

## Platform — Add pricing plan wizard

Steps:

1. **Basics** — plan name/code + draft **version**  
2. **Seats & billing** — on the version; Per seat vs Seat bundle; summary banner  
3. **Features** — on the version; toggle and quantities  
4. **Prices** — on the version; region, interval, amount, extra seat; deactivate + insert to change. Warn: existing customers keep agreed price/version until you change their subscription.  
5. **Listing** — version plan lines  
6. **Publish** — publish version; set as current for sale  

Editing seats/features after publish requires a **new version**, not an in-place edit.

Only platform users see this wizard.

## Tenant billing page

Visible with `read_billing`.

- **Current** plan name, **version number**, seat model, status, renewal date
- Seats used vs **purchased capacity**; active / pending adjustments
- CTA to buy additional seats (prorated quote, e.g. Nov **PKR 500**)
- Feature list and plan lines from that version
- Assigned price (may be inactive): currency, interval, amount, extra seat amount
- **Subscription history** (plan + version + dates)
- Invoices labeled renewal vs mid-cycle (Dec **7000** vs Nov **500**)

Create buttons that can hit a limit show remaining capacity. Surface API codes `feature_not_enabled`, `feature_limit_exceeded`, `seat_limit_exceeded`.

## Navigation

After login, call entitlements. Hide nav for modules that are off. Direct URLs still fail on the API.

## Acceptance criteria

- [ ] Wizard seat step matches the seat-bundle banner math
- [ ] Prices step shows currency from the selected region
- [ ] Gateway picker only lists region-enabled gateways
- [ ] Editing a published price does not mutate the old row's amounts in the UI flow
- [ ] Tenant page shows amounts from the assigned price, even if the catalog has a newer active price
- [ ] Tenant page shows purchased capacity vs used users
- [ ] Mid-cycle buy flow shows prorated amount before confirm
- [ ] Invoices distinguish mid-cycle vs renewal
- [ ] Non-platform user cannot open the wizard

## Notes

Self-serve plan upgrade can be later. Extra-seat purchase is in scope for the tenant billing page once payments exist.
