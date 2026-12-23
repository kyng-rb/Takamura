import { useSyncExternalStore } from 'react';

/**
 * Where the bearer token comes from (DEC-024). Until the Entra app exists it is a local one: from "npm run token", which only
 * the dev server reads, or pasted on the sign-in screen. MSAL will replace this module and nothing else.
 */
const KEY = 'takamura-token';
const SIGNED_OUT = 'signed-out';
export const localToken: string | undefined = import.meta.env.DEV ? import.meta.env.VITE_DEV_TOKEN || undefined : undefined;

const listeners = new Set<() => void>();

function store(value: string) {
  sessionStorage.setItem(KEY, value);
  listeners.forEach((listener) => listener());
}

export function getToken(): string | undefined {
  const kept = sessionStorage.getItem(KEY);
  return kept === SIGNED_OUT ? undefined : (kept ?? localToken);
}

export const signIn = (token: string) => store(token.trim());
export const signOut = () => store(SIGNED_OUT);

export const useToken = () =>
  useSyncExternalStore((listener) => {
    listeners.add(listener);
    return () => listeners.delete(listener);
  }, getToken);
