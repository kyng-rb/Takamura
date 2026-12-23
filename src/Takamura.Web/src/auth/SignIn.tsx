import { Button, Textarea } from '@mantine/core';
import { useState } from 'react';
import { localToken, signIn } from './session';

/** Local sign-in until the Entra app exists (DEC-024). */
export function SignIn() {
  const [token, setToken] = useState('');
  return (
    <main className="band" style={{ minHeight: '100dvh', display: 'grid', placeContent: 'center' }}>
      <form
        className="stack"
        style={{ width: 'min(420px, 88vw)', gap: 18 }}
        onSubmit={(event) => {
          event.preventDefault();
          if (token.trim()) signIn(token);
        }}
      >
        <h1 style={{ fontSize: 44, fontWeight: 800, letterSpacing: '-0.03em' }}>Takamura</h1>
        <p>Give every dollar of the month a job.</p>
        {localToken && <Button onClick={() => signIn(localToken!)}>Continue with the local token</Button>}
        <Textarea
          label="Access token"
          description="Create one with: npm run token -- <subject> <allowed email>"
          styles={{ description: { color: 'var(--on-header-muted)' }, input: { background: 'var(--bg)', color: 'var(--ink)' } }}
          minRows={3}
          value={token}
          onChange={(event) => setToken(event.currentTarget.value)}
          spellCheck={false}
          autoComplete="off"
        />
        <Button type="submit" variant={localToken ? 'default' : 'filled'} style={localToken ? { color: 'inherit', borderColor: 'currentColor' } : undefined}>
          Sign in with this token
        </Button>
      </form>
    </main>
  );
}
