/**
 * The five status tones (canvas: Components › Status colours). Each has its own colour and shape, so a status
 * still reads without colour:
 * - success  solid circle   working, done           (Active, Paid)
 * - info     ring           waiting, nothing wrong  (Invited, Open, Trialing)
 * - warning  diamond        needs attention soon    (Past due, Partly paid, Invite expired)
 * - danger   square         stopped or failed       (Locked, Overdue, Failed)
 * - neutral  faint circle   inactive, closed        (Draft, Cancelled, Archived)
 * Each list maps its own statuses onto these.
 */
export type StatusTone = 'success' | 'info' | 'warning' | 'danger' | 'neutral'
