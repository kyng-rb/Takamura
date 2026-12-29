import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import { currentMonth } from '../../lib/month';
import { problem, renderApp, status } from '../../test/render';

const at = '/rates';
const list = (totalCount = 2) => ({
  items: [{ date: '2027-02-10', rate: 36.62, rowVersion: 'r1' }, { date: '2027-02-01', rate: 36.5, rowVersion: 'r2' }],
  page: 1, pageSize: 50, totalCount,
});
const answers = { 'GET /exchange-rates': list() };

async function fill(user: ReturnType<typeof renderApp>['user'], form: HTMLElement, rate: string) {
  const field = within(form).getByRole('textbox', { name: 'Córdobas per dollar' });
  await user.clear(field);
  await user.type(field, rate);
}

it('lists the rates, newest first, in córdobas per dollar', async () => {
  renderApp(at, answers);
  const rows = await screen.findAllByRole('row');
  expect(rows[1]).toHaveTextContent('Feb 10, 2027');
  expect(rows[1]).toHaveTextContent('C$36.62');
  expect(rows[2]).toHaveTextContent('C$36.50');
});

it('records the rate of a day and shows the API warnings', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'PUT /exchange-rates/2027-02-12': status(201, { date: '2027-02-12', rate: 36.7, rowVersion: 'r3', warnings: ['2 bills in córdobas now use this rate'] }) });
  await user.click(await screen.findByRole('button', { name: 'Record a rate' }));
  const form = await screen.findByRole('dialog', { name: 'Record a rate' });
  await user.clear(within(form).getByLabelText('Date'));
  await user.type(within(form).getByLabelText('Date'), '2027-02-12');
  await fill(user, form, '36.7');
  await user.click(within(form).getByRole('button', { name: 'Save rate' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'PUT', path: '/exchange-rates/2027-02-12', ifMatch: null, body: { rate: 36.7 } }]));
  expect(await screen.findByText('2 bills in córdobas now use this rate')).toBeInTheDocument();
});

it('takes the rates announced for next year, and no later', async () => {
  const { user } = renderApp(at, answers);
  await user.click(await screen.findByRole('button', { name: 'Record a rate' }));
  const date = within(await screen.findByRole('dialog', { name: 'Record a rate' })).getByLabelText('Date');
  expect(date).toHaveAttribute('max', `${currentMonth().year + 1}-12-31`);
});

it('replaces the rate of a day already recorded, with its version', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'PUT /exchange-rates/2027-02-10': { date: '2027-02-10', rate: 36.65, rowVersion: 'r9', warnings: [] } });
  await user.click(await screen.findByRole('button', { name: 'Edit rate of Feb 10, 2027' }));
  const form = await screen.findByRole('dialog', { name: 'Edit rate' });
  expect(within(form).getByLabelText('Date')).toBeDisabled();
  await fill(user, form, '36.6543');
  await user.click(within(form).getByRole('button', { name: 'Save rate' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'PUT', path: '/exchange-rates/2027-02-10', ifMatch: '"r1"', body: { rate: 36.6543 } }]));
});

it('uses the stored version when a rate is recorded for a day that has one', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'PUT /exchange-rates/2027-02-01': { date: '2027-02-01', rate: 36.55, rowVersion: 'r9', warnings: [] } });
  await user.click(await screen.findByRole('button', { name: 'Record a rate' }));
  const form = await screen.findByRole('dialog', { name: 'Record a rate' });
  await user.clear(within(form).getByLabelText('Date'));
  await user.type(within(form).getByLabelText('Date'), '2027-02-01');
  await fill(user, form, '36.55');
  await user.click(within(form).getByRole('button', { name: 'Save rate' }));
  await waitFor(() => expect(writes()).toMatchObject([{ path: '/exchange-rates/2027-02-01', ifMatch: '"r2"' }]));
});

it('tells a person who is not an admin what the API said', async () => {
  const { user } = renderApp(at, { ...answers, 'PUT /exchange-rates/2027-02-10': problem(403) });
  await user.click(await screen.findByRole('button', { name: 'Edit rate of Feb 10, 2027' }));
  await user.click(await screen.findByRole('button', { name: 'Save rate' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('You are not allowed to do this');
});

it('deletes a rate after asking, and shows the warnings the API sends', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'DELETE /exchange-rates/2027-02-01': { warnings: ['3 bills in córdobas now have no rate'] } });
  await user.click(await screen.findByRole('button', { name: 'Delete rate of Feb 1, 2027' }));
  expect(writes()).toHaveLength(0);
  await user.click(await screen.findByRole('button', { name: 'Delete rate' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'DELETE', path: '/exchange-rates/2027-02-01', ifMatch: '"r2"' }]));
  expect(await screen.findByText('3 bills in córdobas now have no rate')).toBeInTheDocument();
});

it('deletes a rate when the API answers with nothing, and pages', async () => {
  const { user, writes, sent } = renderApp(at, { 'GET /exchange-rates': list(120), 'DELETE /exchange-rates/2027-02-10': status(204) });
  await user.click(await screen.findByRole('button', { name: 'Delete rate of Feb 10, 2027' }));
  await user.click(await screen.findByRole('button', { name: 'Delete rate' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'DELETE', path: '/exchange-rates/2027-02-10', ifMatch: '"r1"' }]));
  await user.click(screen.getByRole('button', { name: 'Next' }));
  await waitFor(() => expect(sent.at(-1)!.query).toMatchObject({ page: '2' }));
});
