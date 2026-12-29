import { CacheLookupPolicy, InteractionRequiredAuthError, PublicClientApplication } from '@azure/msal-browser';

/** Signing in with Entra (DEC-003). Only a build that names the tenant has it: locally the token is one of our own. */
function create(clientId: string, authority: string, scope: string) {
  const home = `${window.location.origin}/`;
  const client = new PublicClientApplication({
    auth: { clientId, authority, knownAuthorities: [new URL(authority).host], redirectUri: home, postLogoutRedirectUri: home },
    cache: { cacheLocation: 'sessionStorage' },
  });
  const scopes = [scope];
  const account = () => client.getAllAccounts()[0];
  return {
    /** Before anything else: it picks up the answer when the person comes back from Entra. */
    async start() {
      await client.initialize();
      await client.handleRedirectPromise();
    },
    session: () => account()?.homeAccountId,
    /** The kept token, or a new one when it is about to end. None when the person has to sign in again. */
    async token() {
      const known = account();
      if (!known) return undefined;
      try {
        return (await client.acquireTokenSilent({ scopes, account: known, cacheLookupPolicy: CacheLookupPolicy.AccessTokenAndRefreshToken })).accessToken;
      } catch (error) {
        if (error instanceof InteractionRequiredAuthError) return undefined;
        throw error;
      }
    },
    signIn: () => client.loginRedirect({ scopes }),
    /** Forgets the person here, without leaving the page. */
    forget: () => client.clearCache(),
    signOut: () => client.logoutRedirect({ account: account() }),
  };
}

const { VITE_ENTRA_CLIENT_ID: clientId, VITE_ENTRA_AUTHORITY: authority, VITE_ENTRA_SCOPE: scope } = import.meta.env;

export const entra = clientId && authority && scope ? create(clientId, authority, scope) : undefined;
