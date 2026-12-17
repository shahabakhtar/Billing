/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** API origin. Development uses https://localhost:7127 from .env.development. */
  readonly VITE_API_BASE_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
