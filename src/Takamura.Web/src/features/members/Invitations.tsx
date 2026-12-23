import { Button, Select, TextInput } from '@mantine/core';
import { useClipboard } from '@mantine/hooks';
import { CheckIcon, CopyIcon, PlusIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { api, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { formatMoment } from '../../lib/month';
import { FormModal } from '../../ui/FormModal';
import { Loaded } from '../../ui/Page';

/** The link someone opens to join. The token goes after "#" so it never reaches a server or its logs (UC-004). */
const linkFor = (token: string) => `${window.location.origin}/join#${encodeURIComponent(token)}`;

/** Invitations of the budget: the owner invites by email and role, and hands over the link (UC-003). */
export function Invitations({ budgetId }: { budgetId: number }) {
  const invitations = useQuery(queries.invitations(budgetId));
  const [inviting, setInviting] = useState(false);
  const [created, setCreated] = useState<Schemas['CreatedInvitation'] | null>(null);
  const cancel = useWrite((invitation: Schemas['InvitationItem']) => read(api.DELETE('/api/invitations/{invitationId}', { params: { path: { invitationId: invitation.id } } })), { done: 'Invitation cancelled' });

  return (
    <section className="stack" aria-labelledby="invitations">
      <div className="row between">
        <h2 id="invitations" className="section-title">Invitations</h2>
        <Button leftSection={<PlusIcon weight="bold" aria-hidden />} onClick={() => setInviting(true)}>Invite someone</Button>
      </div>
      {created && <InviteLink invitation={created} onHide={() => setCreated(null)} />}
      <Loaded query={invitations} height={80}>
        {(list) =>
          list.length === 0 ? (
            <p className="muted">Nobody has been invited yet.</p>
          ) : (
            <div className="table-box">
              <table className="table cards">
                <thead>
                  <tr>
                    <th scope="col">Email</th>
                    <th scope="col">Role</th>
                    <th scope="col">State</th>
                    <th scope="col">Expires</th>
                    <th scope="col"><span className="visually-hidden">Actions</span></th>
                  </tr>
                </thead>
                <tbody>
                  {list.map((invitation) => (
                    <tr key={invitation.id}>
                      <th scope="row">{invitation.email}</th>
                      <td data-label="Role">{invitation.role}</td>
                      <td data-label="State"><span className="badge">{invitation.state}</span></td>
                      <td data-label="Expires">{formatMoment(invitation.expiresAt)}</td>
                      <td>
                        {invitation.state === 'Pending' && (
                          <Button variant="default" aria-label={`Cancel invitation for ${invitation.email}`} loading={cancel.isPending} onClick={() => cancel.mutate(invitation)}>Cancel</Button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        }
      </Loaded>
      {inviting && <InviteForm budgetId={budgetId} onClose={() => setInviting(false)} onCreated={setCreated} />}
    </section>
  );
}

function InviteForm({ budgetId, onClose, onCreated }: { budgetId: number; onClose: () => void; onCreated: (invitation: Schemas['CreatedInvitation']) => void }) {
  const [draft, setDraft] = useState({ email: '', role: 'Editor' });
  const invite = useWrite(() => read(api.POST('/api/budgets/{budgetId}/invitations', { params: { path: { budgetId } }, body: draft })), {
    quiet: true,
    onDone: (invitation) => {
      onCreated(invitation);
      onClose();
    },
  });
  return (
    <FormModal
      opened size="md" title="Invite someone" submit="Create invitation" busy={invite.isPending} error={invite.error} onClose={onClose}
      onSubmit={(event: FormEvent) => {
        event.preventDefault();
        invite.mutate(undefined);
      }}
    >
      <p className="muted">Takamura sends no email. You get a link to give to the person.</p>
      <TextInput label="Email" type="email" value={draft.email} onChange={(event) => setDraft({ ...draft, email: event.currentTarget.value })} data-autofocus />
      <Select label="Role" data={['Editor', 'Viewer']} value={draft.role} allowDeselect={false} onChange={(role) => setDraft({ ...draft, role: role ?? draft.role })} />
    </FormModal>
  );
}

function InviteLink({ invitation, onHide }: { invitation: Schemas['CreatedInvitation']; onHide: () => void }) {
  const clipboard = useClipboard({ timeout: 2000 });
  const link = linkFor(invitation.token);
  return (
    <div className="panel stack" role="status">
      <p>
        <strong>Give this link to the person you invited.</strong> It is shown only now, and it expires on {formatMoment(invitation.expiresAt)}.
      </p>
      <div className="row" style={{ flexWrap: 'nowrap' }}>
        <TextInput className="grow" aria-label="Invitation link" readOnly value={link} onFocus={(event) => event.currentTarget.select()} />
        <Button variant="solid" leftSection={clipboard.copied ? <CheckIcon aria-hidden /> : <CopyIcon aria-hidden />} onClick={() => clipboard.copy(link)}>
          {clipboard.copied ? 'Copied' : 'Copy link'}
        </Button>
      </div>
      <Button variant="subtle" style={{ alignSelf: 'start' }} onClick={onHide}>Hide link</Button>
    </div>
  );
}
