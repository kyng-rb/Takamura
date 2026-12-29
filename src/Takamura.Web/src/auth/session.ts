import { useSyncExternalStore } from 'react';
import { entra } from './entra';

/**
 * Who is signed in and where the bearer token comes from (DEC-024). Deployed, it is Entra. Locally it is a token of our own:
 * from "npm run token", which only the dev server reads, or pasted on the sign-in screen.
 */
const KEY = 'takamura-token';
const SIGNED_OUT = 'signed-out';
export const localToken: string | undefined = import.meta.env.DEV ? import.meta.env.VITE_DEV_TOKEN || undefined : undefined;

const listeners = new Set<() => void>();
const changed = () => listeners.forEach((listener) => listener());

function store(value: string) {
  sessionStorage.setItem(KEY, value);
  changed();
}

function local(): string | undefined {
  const kept = sessionStorage.getItem(KEY);
  return kept === SIGNED_OUT ? undefined : (kept ?? localToken);
}

/** Before the first render. */
export const start = async () => entra?.start();

export const getToken = async () => (entra ? entra.token() : local());

export const signIn = (token: string) => store(token.trim());

/** The API no longer accepts the token: back to the sign-in screen, without leaving the page. */
export async function endSession() {
  if (!entra) return store(SIGNED_OUT);
  await entra.forget();
  changed();
}

/** The person asked to leave. */
export const signOut = () => (entra ? entra.signOut() : endSession());

/** Names the session, and stays the same while its token is renewed. */
export const useSession = () =>
  useSyncExternalStore((listener) => {
    listeners.add(listener);
    return () => listeners.delete(listener);
  }, entra ? entra.session : local);
