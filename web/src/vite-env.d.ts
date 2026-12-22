/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Absolute API origin. Empty in development because Vite proxies /api to the .NET host. */
  readonly VITE_API_BASE_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
