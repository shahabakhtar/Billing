# 07 — Usage counters and reconcile

**Status:** Not started  
**Depends on:** 05  
**Blocks:** 08

## Goal

Know how much of each limited feature a tenant is using, and repair drift once a day.

## What is counted

| Feature | Source | When it changes |
|---------|--------|-----------------|
| `users` (seats) | Count of users for the tenant | Live count |
| `employees` | Count of active employees | Live count |
| `projects` | Count of projects | Live count |
| `boards` | Count of boards (if quota) | Live count |
| `storage` | `UsageCounter` in MB | Add on file save, subtract on delete |

Boolean features have no usage.

For storage, create a `UsageCounter` for the subscription period. When the period rolls, copy `Used` forward — files are still there.

## Reconcile job

Hangfire daily job (same style as `src/WebApi/HangfireJobs/`).

For each active subscription:

- Recount live quotas.
- Sum stored file sizes and set storage `Used`.
- Log when the stored storage number differed.

Run with an explicit tenant id or `IgnoreQueryFilters()`. Do not run under an empty tenant and see zero rows.

## Acceptance criteria

- [ ] Saving a file increases storage usage
- [ ] Deleting a file decreases it
- [ ] Reconcile rewrites storage from real files
- [ ] New period keeps the storage total
- [ ] Seat usage is the live user count

## Notes

Seat enforcement in step 06 can count live users before this job exists. This step makes the billing page numbers trustworthy.
