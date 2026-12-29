import { webcrypto } from 'node:crypto';
import { NavigationClient } from '@azure/msal-browser';
import { loadEnv } from 'vite';
import { afterEach, expect, it, vi } from 'vitest';

// What our tenant answers: it names itself by its id, and MSAL refuses an address it can't match with that.
const tenant = 'https://nekotacamp.ciamlogin.com/3f7f5667-d2a7-4611-9446-6b719e28140c';
const discovery = {
  issuer: 'https://3f7f5667-d2a7-4611-9446-6b719e28140c.ciamlogin.com/3f7f5667-d2a7-4611-9446-6b719e28140c/v2.0',
  authorization_endpoint: `${tenant}/oauth2/v2.0/authorize`,
  token_endpoint: `${tenant}/oauth2/v2.0/token`,
  jwks_uri: `${tenant}/discovery/v2.0/keys`,
};

afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

it('the deployed settings are accepted by the real sign-in library', async () => {
  for (const [name, value] of Object.entries(loadEnv('production', process.cwd()))) vi.stubEnv(name, value);
  vi.stubGlobal('crypto', webcrypto);
  vi.stubGlobal('fetch', async () => new Response(JSON.stringify(discovery), { headers: { 'Content-Type': 'application/json' } }));
  const { entra } = await import('./entra');
  await entra!.start();
  const leaving = new Promise<string>((done) => {
    vi.spyOn(NavigationClient.prototype, 'navigateExternal').mockImplementation(async (address) => {
      done(address);
      return true;
    });
  });
  const outcome = await Promise.race([leaving, entra!.signIn().then(() => leaving, (error: Error) => error.message)]);
  expect(outcome).toContain(`${tenant}/oauth2/v2.0/authorize?`);
}, 15_000);
