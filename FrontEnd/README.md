# Billing frontend

Vue 3, TypeScript and Vite. UI components from [shadcn-vue](https://www.shadcn-vue.com/) (Tailwind CSS 4, Reka UI). Vue Router, Pinia, axios. Unit tests with Vitest.

## Run locally

Start the API first (see `Backend/README.md`); it listens on `http://localhost:5225`. Then:

```text
cd FrontEnd
npm install
npm run dev
```

Open http://localhost:5173. The dev server forwards `/api` and `/health` to the API, so no CORS setup is needed. To point it at another API, set `VITE_API_PROXY_TARGET` (for example in `.env.local`).

## Checks

```text
npm run type-check
npm run test
npm run build
```

Every frontend task ends with all three passing.

## Structure

| Path | What it holds |
|---|---|
| `src/components/ui/` | shadcn-vue components. They are our code: change them freely. |
| `src/lib/api.ts` | API client: adds the bearer token, unwraps `{ data, success, errors }`, turns every failure into `ApiError` with the server's message |
| `src/services/http.ts` | The app's single API client instance |
| `src/router/` | Routes |
| `src/views/` | Pages, grouped by area: `auth`, `admin`, `not-found` |

Add a shadcn-vue component with `npx shadcn-vue@2.9.0 add <name>`.

## Production builds

`npm run build` writes static files to `dist/`. Set `VITE_API_BASE_URL` to the API origin at build time when the API is on another host; the API must then list the frontend origin in `CorsOrigins`.
