import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import type { Schemas } from '../../api/client';
import { budget, problem, renderApp, status } from '../../test/render';

const at = '/budgets/7/members';
const member = (memberId: number, userId: number, displayName: string, role: Schemas['BudgetRole']): Schemas['MemberItem'] =>
  ({ memberId, userId, displayName, email: `${displayName.toLowerCase()}@example.com`, role, joinedAt: '2027-01-10T15:00:00Z', rowVersion: `m${memberId}` });
const members = [member(1, 1, 'Ana', 'Owner'), member(2, 2, 'Luis', 'Editor'), member(3, 3, 'Eva', 'Viewer')];
const invitation = (id: number, email: string, state: Schemas['InvitationStatus']): Schemas['InvitationItem'] =>
  ({ id, email, role: 'Viewer', state, expiresAt: '2027-02-20T15:00:00Z', createdAt: '2027-02-13T15:00:00Z' });
const answers = { 'GET /budgets/7/members': members, 'GET /budgets/7/invitations': [invitation(9, 'pending@example.com', 'Pending'), invitation(8, 'old@example.com', 'Declined')] };
const asLuis = { ...answers, 'GET /me': { id: 2, email: 'luis@example.com', displayName: 'Luis', rowVersion: 'u2' }, 'GET /budgets/7': { ...budget, role: 'Editor' } };

it('lists who has access with their role and when they joined', async () => {
  renderApp(at, answers);
  const row = await screen.findByRole('row', { name: /Luis/ });
  expect(row).toHaveTextContent('luis@example.com');
  expect(row).toHaveTextContent('Jan 10, 2027');
  expect(screen.getByRole('row', { name: /Ana/ })).toHaveTextContent('Owner');
});

it('changes a role with the version read', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'PATCH /members/2': { ...members[1], role: 'Viewer' } });
  await user.click(await screen.findByRole('combobox', { name: 'Role of Luis' }));
  await user.click(await screen.findByRole('option', { name: 'Viewer' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'PATCH', path: '/members/2', ifMatch: '"m2"', body: { role: 'Viewer' } }]));
});

it('removes a member only after asking', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'DELETE /members/3': status(204) });
  await user.click(await screen.findByRole('button', { name: 'Remove Eva' }));
  expect(writes()).toHaveLength(0);
  await user.click(await screen.findByRole('button', { name: 'Remove member' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'DELETE', path: '/members/3', ifMatch: '"m3"' }]));
});

it('transfers ownership saying what happens to both people', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'POST /budgets/7/transfer-ownership': status(204) });
  await user.click(await screen.findByRole('button', { name: 'Make Luis the owner' }));
  const dialog = await screen.findByRole('dialog', { name: 'Make Luis the owner?' });
  expect(dialog).toHaveTextContent('Luis becomes the owner and you become an editor');
  await user.click(within(dialog).getByRole('button', { name: 'Transfer ownership' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'POST', path: '/budgets/7/transfer-ownership', body: { userId: 2 } }]));
});

it('lets someone who is not the owner leave, and never asks for invitations', async () => {
  const { user, writes, sent } = renderApp(at, { ...asLuis, 'DELETE /members/2': status(204) });
  await screen.findByRole('row', { name: /Eva/ });
  expect(screen.queryByRole('button', { name: 'Remove Eva' })).not.toBeInTheDocument();
  expect(screen.queryByRole('combobox', { name: /Role of/ })).not.toBeInTheDocument();
  expect(sent.some((one) => one.path.endsWith('/invitations'))).toBe(false);
  await user.click(screen.getByRole('button', { name: 'Leave budget' }));
  await user.click(await screen.findByRole('button', { name: 'Leave' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'DELETE', path: '/members/2', ifMatch: '"m2"' }]));
  expect(await screen.findByRole('heading', { name: 'Your budgets' })).toBeInTheDocument();
});

it('shows the invitation link once, with the token only in the fragment', async () => {
  const created = { id: 10, token: 'abc-DEF_123', expiresAt: '2027-02-21T15:00:00Z', warnings: [] };
  const { user, writes, sent } = renderApp(at, { ...answers, 'POST /budgets/7/invitations': status(201, created) });
  await user.click(await screen.findByRole('button', { name: 'Invite someone' }));
  const form = await screen.findByRole('dialog', { name: 'Invite someone' });
  await user.type(within(form).getByRole('textbox', { name: 'Email' }), 'nuevo@example.com');
  await user.click(within(form).getByRole('combobox', { name: 'Role' }));
  await user.click(await screen.findByRole('option', { name: 'Viewer' }));
  await user.click(within(form).getByRole('button', { name: 'Create invitation' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'POST', path: '/budgets/7/invitations', body: { email: 'nuevo@example.com', role: 'Viewer' } }]));
  const link = await screen.findByRole('textbox', { name: 'Invitation link' });
  expect(link).toHaveValue(`${window.location.origin}/join#abc-DEF_123`);
  expect(screen.getByText(/shown only now/)).toHaveTextContent('Feb 21, 2027');
  await user.click(screen.getByRole('button', { name: 'Copy link' }));
  expect(await navigator.clipboard.readText()).toBe(`${window.location.origin}/join#abc-DEF_123`);
  expect(sent.some((one) => JSON.stringify([one.path, one.query]).includes('abc-DEF_123'))).toBe(false);
});

it('lists invitations and cancels only a pending one', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'DELETE /invitations/9': status(204) });
  const old = await screen.findByRole('row', { name: /old@example.com/ });
  expect(old).toHaveTextContent('Declined');
  expect(within(old).queryByRole('button')).not.toBeInTheDocument();
  await user.click(screen.getByRole('button', { name: 'Cancel invitation for pending@example.com' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'DELETE', path: '/invitations/9', ifMatch: null }]));
});

it('shows what the API says when an invitation is refused', async () => {
  const { user } = renderApp(at, { ...answers, 'POST /budgets/7/invitations': problem(400, 'A member with this email already exists') });
  await user.click(await screen.findByRole('button', { name: 'Invite someone' }));
  await user.click(await screen.findByRole('button', { name: 'Create invitation' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('A member with this email already exists');
});

it('offers to accept or decline an invitation and does nothing on its own', async () => {
  const { user, writes } = renderApp('/join#tok%2B1', { 'POST /invitations/accept': { budgetId: 7, title: 'Casa 2027', role: 'Viewer' } });
  const accept = await screen.findByRole('button', { name: 'Accept' });
  expect(screen.getByRole('button', { name: 'Decline' })).toBeInTheDocument();
  expect(writes()).toHaveLength(0);
  await user.click(accept);
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'POST', path: '/invitations/accept', body: { token: 'tok+1' } }]));
  await waitFor(() => expect(document.title).toContain('Casa 2027'));
});

it('declines an invitation and goes to the budgets', async () => {
  const { user, writes } = renderApp('/join#tok', { 'POST /invitations/decline': status(204) });
  await user.click(await screen.findByRole('button', { name: 'Decline' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'POST', path: '/invitations/decline', body: { token: 'tok' } }]));
  expect(await screen.findByRole('heading', { name: 'Your budgets' })).toBeInTheDocument();
});

it('takes a pasted link when the address has no token, and shows the API error', async () => {
  const { user, writes } = renderApp('/join', { 'POST /invitations/accept': problem(404, 'Invitation does not exist') });
  await user.type(await screen.findByRole('textbox', { name: 'Invitation link or code' }), `${window.location.origin}/join#pasted-1`);
  await user.click(screen.getByRole('button', { name: 'Accept' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Invitation does not exist');
  expect(writes()[0]).toMatchObject({ body: { token: 'pasted-1' } });
});
