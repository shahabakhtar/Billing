# 13 — Frontend

**Status:** Not started  
**Depends on:** 06, 08, 09, 11, 12  
**Blocks:** none

## Goal

Two surfaces in `web/`: the platform plan wizard and the tenant billing page (seats, upgrades, invoices). The API remains the gate.

## Platform — Add pricing plan wizard

1. **Basics** — plan name/code + draft **version**  
2. **Seats & billing** — on the version  
3. **Features** — on the version  
4. **Prices** — deactivate + insert to change published prices  
5. **Listing** — plan lines  
6. **Publish** — set version current for sale  

Only platform users see this wizard.

## Tenant billing page

Visible with `read_billing`.

- Current plan name, version, status, **renewal date**
- Seats used vs purchased capacity; buy additional seats (step 11 quote)
- **Upgrade plan** flow (step 12): show unused credit, new prorated cost, amount payable now, next full charge
- Downgrade: schedule for next renewal (copy explains no immediate switch)
- Subscription history
- Invoices: renewal, mid-cycle seats, plan upgrade (credit + charge lines)

Surface API codes: `feature_not_enabled`, `feature_limit_exceeded`, `seat_limit_exceeded`.

## Navigation

Entitlements after login hide modules that are off.

## Acceptance criteria

- [ ] Wizard matches seat-bundle and regional price behavior
- [ ] Tenant sees capacity and can purchase prorated seats
- [ ] Upgrade preview matches the $10→$20 / $5 payable example math from the API
- [ ] Upgrade does not show as active until payment succeeds
- [ ] Invoices show credit and charge lines for upgrades
- [ ] Non-platform user cannot open the plan wizard

## Notes

Self-serve upgrade and mid-cycle seats depend on steps 10–12 being live.
