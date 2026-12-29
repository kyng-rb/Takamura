/// <reference types="vite/client" />
interface ImportMetaEnv {
  readonly VITE_DEV_TOKEN?: string;
  readonly VITE_ENTRA_AUTHORITY?: string;
  readonly VITE_ENTRA_CLIENT_ID?: string;
  readonly VITE_ENTRA_SCOPE?: string;
}
