import { screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';

// Entra itself is the only thing replaced: what it is asked, and what it answers.
const entra = vi.hoisted(() => ({
  accounts: [] as { homeAccountId: string }[],
  loginRedirect: vi.fn(async () => {}),
  logoutRedirect: vi.fn(async () => {}),
  acquireTokenSilent: vi.fn(),
}));
vi.mock('@azure/msal-browser', async (original) => ({
  ...(await original<typeof import('@azure/msal-browser')>()),
  PublicClientApplication: class {
    initialize = async () => {};
    handleRedirectPromise = async () => null;
    getAllAccounts = () => entra.accounts;
    clearCache = async () => { entra.accounts = []; };
    loginRedirect = entra.loginRedirect;
    logoutRedirect = entra.logoutRedirect;
    acquireTokenSilent = entra.acquireTokenSilent;
  },
}));

const scopes = ['api://takamura/access_as_user'];

beforeEach(() => {
  vi.resetModules();
  vi.stubEnv('VITE_ENTRA_AUTHORITY', 'https://tenant.test/');
  vi.stubEnv('VITE_ENTRA_CLIENT_ID', 'web');
  vi.stubEnv('VITE_ENTRA_SCOPE', scopes[0]!);
  entra.accounts = [{ homeAccountId: 'ana' }];
  entra.acquireTokenSilent.mockReset().mockResolvedValue({ accessToken: 'from-entra' });
});
afterEach(() => vi.unstubAllEnvs());

async function open(address: string, answers = {}) {
  const { start } = await import('./session');
  await start();
  const { renderApp } = await import('../test/render');
  const app = renderApp(address, answers);
  const answer = globalThis.fetch;
  const tokens: (string | null)[] = [];
  vi.stubGlobal('fetch', (request: Request) => {
    tokens.push(request.headers.get('Authorization'));
    return answer(request);
  });
  return { ...app, tokens };
}

it('signs in with Entra, and never asks for a token', async () => {
  entra.accounts = [];
  const { user } = await open('/');
  await user.click(await screen.findByRole('button', { name: 'Sign in' }));
  expect(entra.loginRedirect).toHaveBeenCalledWith({ scopes });
  expect(screen.queryByLabelText('Access token')).not.toBeInTheDocument();
});

it('sends the token Entra gives, asking for it on every request so it is renewed', async () => {
  const { tokens, user } = await open('/settings', { 'PATCH /me': { id: 1, email: 'ana@example.com', displayName: 'Ana María', rowVersion: 'u2' } });
  const name = await screen.findByRole('textbox', { name: /name/i });
  entra.acquireTokenSilent.mockResolvedValue({ accessToken: 'renewed' });
  await user.type(name, ' María');
  await user.click(screen.getByRole('button', { name: /save/i }));
  await waitFor(() => expect(tokens).toContain('Bearer renewed'));
});

it('goes back to the sign-in screen when Entra wants the person again', async () => {
  const { InteractionRequiredAuthError } = await import('@azure/msal-browser');
  entra.acquireTokenSilent.mockRejectedValue(new InteractionRequiredAuthError('interaction_required', 'a-test'));
  await open('/', { 'GET /budgets': new Response(null, { status: 401 }) });
  expect(await screen.findByRole('button', { name: 'Sign in' })).toBeInTheDocument();
  expect(entra.logoutRedirect).not.toHaveBeenCalled();
});

it('signs out of Entra too', async () => {
  const { user } = await open('/settings');
  await user.click(await screen.findByRole('button', { name: 'Sign out' }));
  expect(entra.logoutRedirect).toHaveBeenCalled();
});
