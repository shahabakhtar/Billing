# Daily Status

Personal / local day logs for work done in Cursor sessions.  
**Status files are gitignored** — only this README is tracked.

## File naming

```
YYYY-MM-DD-status.md
```

Examples:

- `2026-10-28-status.md`
- `2026-11-01-status.md`

One file per calendar day. Append new session work to that day’s file (newest session at the top).

## How to use (agent / you)

1. At the start or end of a session, open or create `markdowns/DailyStatus/YYYY-MM-DD-status.md` for **today’s date**.
2. Add a session block with what was done (bullets).
3. Do **not** commit `*-status.md` files (they stay local via `.gitignore`).

## Suggested template

Use **Backend** / **Frontend** headings under each session when work spans either side.

```md
# YYYY-MM-DD — Daily Status

## Session — optional title

### Backend
- …

### Frontend
- …

## Session — earlier

### Frontend
- …
```

## Location

`markdowns/DailyStatus/`
