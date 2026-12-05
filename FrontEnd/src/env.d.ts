/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** API origin for production builds, e.g. https://billing-api.example.com. Empty in development (the dev server proxies /api). */
  readonly VITE_API_BASE_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
