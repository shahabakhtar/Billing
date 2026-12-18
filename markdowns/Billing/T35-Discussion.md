# T35 — Entitlement Service & Feature Usage: Design Discussion

**Date:** 2026-12-18  
**Status:** Pending answers — do not start building yet

---

## Prerequisite (noted 2026-12-18)

Before T35 can be fully meaningful, **organizations must be created in all three applications** (Suites, TimeLinks, Mattermost) at the time the organization is created in billing. This is T47 / the background provisioning flow already noted in the roadmap ("Products, later" row). Decide whether to build that first or in parallel.

---

## What T35 Covers

### Half A — Entitlement read side
Given an organization's current subscription, return: which features are on/off, their limits (from the subscription snapshot copy + active extras), and the subscription status. Products cache this and enforce it. No usage counting involved.

### Half B — Usage counting (write side)
Keep a **running count** per organization per countable feature (one row each, not an event log). Products push count updates; billing asks for a full recount once a day to correct drift. Feeds into: fit check (T46), renewal invoice (T43), before-creation check (T36).

---

## Recommended Split

**T35a** — Entitlement read side only. Pure read logic from snapshot + extras. Unblocks T38 and makes the fit check real. No push infrastructure, no T37 dependency.

**T35b** — Usage counting. The `OrganizationFeatureUsage` table, the push endpoint, the daily recount job. Build only after answering the open questions below and after T37 gives service-to-service auth.

---

## Open Questions (must be answered before T35b)

These are from the roadmap's own "ask the owner before building" list, plus one added from the discussion:

### 1. Race condition on the last free slot
Two requests arrive simultaneously trying to fill the last available seat/item.  
Options:
- **Check-and-reserve:** lock the count row, check, increment, release — consistent but slightly slower.
- **Allow it, correct at recount:** easier, but briefly over the limit.

**Answer:** ___

### 2. What counts as "in use" per feature?
Each product has items in various states. Does billing count:
- Archived projects?
- Items in trash (soft-deleted, not yet purged)?
- Invited users who have not yet accepted?
- Deactivated users (roadmap already says "active users only" for users — confirm this applies product-side too)?

**Answer per feature:** ___

### 3. Limits during a trial
When an organization is on a trial subscription, do they get:
- The full plan limits (same as a paid Active subscription)?
- Unlimited (no limits during trial)?
- Zero (no access until paid)?

**Answer:** ___

### 4. Shared features across products
If Suites and TimeLinks both expose a "Users" feature, are the counts:
- **Separate** per product (10 Suites users + 10 TimeLinks users = two separate limits)?
- **Shared** (one pool of 10 users across both products)?
- **Reported by one product only** (which one)?

**Answer:** ___

### 5. T37 dependency
Products cannot securely call billing (to push counts) without service-to-service auth (T37).  
Options:
- Build T37 before T35b.
- Use a temporary unsigned/shared-secret endpoint for T35b, replace with T37 later.
- Build T35a now, defer T35b until T37 is ready.

**Answer:** ___

---

## Three Architecture Options Discussed

| | Option A — Push | Option B — Pull | Option C — Hybrid |
|---|---|---|---|
| **How it works** | Products push counts to billing on change | Billing calls products to get counts on demand | Products push; billing also triggers recount pull daily |
| **Pros** | Near-real-time, simple row per org+feature | No drift, products are authoritative | Best of both: fast + drift correction |
| **Cons** | Drift if push fails; needs T37; open questions on what counts | Billing depends on products being up; latency; conflicts with "billing down" safeguard | More infrastructure; still needs T37 |
| **Fits roadmap** | ✅ (this is what roadmap proposes) | ❌ | ✅ (refinement of A) |

**Recommendation:** Option A/C (push with daily recount), split into T35a first.
