import { Button, TextInput } from '@mantine/core';
import { useLocation, useNavigate } from '@tanstack/react-router';
import { useState } from 'react';
import { api, read } from '../../api/client';
import { useWrite } from '../../api/queries';
import { openBudget } from '../../app/open-budget';
import { FormErrors } from '../../ui/FormModal';
import { Page } from '../../ui/Page';

/** The token in an address fragment, a whole link or the token alone. */
function tokenIn(text: string) {
  const raw = text.trim().replace(/^.*#/, '');
  try {
    return decodeURIComponent(raw);
  } catch {
    return raw;
  }
}

/** Where an invitation link lands (UC-004). The token stays in the fragment, so it is never sent to a server until the person chooses. */
export function JoinPage() {
  const hash = useLocation({ select: (location) => location.hash });
  const navigate = useNavigate();
  const [typed, setTyped] = useState('');
  const token = tokenIn(hash) || tokenIn(typed);
  const hasLink = tokenIn(hash) !== '';

  const accept = useWrite(() => read(api.POST('/api/invitations/accept', { body: { token } })), {
    quiet: true,
    done: 'You joined the budget',
    onDone: (joined) => void navigate(openBudget(joined.budgetId)),
  });
  const decline = useWrite(() => read(api.POST('/api/invitations/decline', { body: { token } })), { quiet: true, done: 'Invitation declined', onDone: () => void navigate({ to: '/' }) });
  const error = accept.error ?? decline.error;

  return (
    <Page title="Join a budget" lead="Someone shared a budget with you. Nothing happens until you choose.">
      <div className="panel stack" style={{ maxWidth: 560 }}>
        {hasLink ? <p>This link holds an invitation.</p> : <TextInput label="Invitation link or code" description="Paste the link you were sent, or just its code." value={typed} onChange={(event) => setTyped(event.currentTarget.value)} />}
        {error && <FormErrors error={error} />}
        <div className="row">
          <Button loading={accept.isPending} disabled={token === '' || decline.isPending} onClick={() => accept.mutate(undefined)}>Accept</Button>
          <Button variant="default" loading={decline.isPending} disabled={token === '' || accept.isPending} onClick={() => decline.mutate(undefined)}>Decline</Button>
        </div>
      </div>
    </Page>
  );
}
