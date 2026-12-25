import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import type { Schemas } from '../../api/client';
import { problem, renderApp } from '../../test/render';

const at = '/budgets/7/history';
const entry = (part: Partial<Schemas['HistoryItem']>): Schemas['HistoryItem'] =>
  ({ at: '2027-02-14T20:30:00Z', user: { userId: 1, displayName: 'Ana' }, entity: 'Bill', entityId: 12, action: 'Created', changes: {}, ...part });
const page = (items: Schemas['HistoryItem'][], totalCount = items.length) => ({ items, page: 1, pageSize: 50, totalCount });
const line = (subCategoryId: number, originalAmount: number) => ({ position: 1, subCategoryId, description: null, quantity: null, originalAmount });

it('lists who changed what, newest first, and calls a system change automatic', async () => {
  renderApp(at, {
    'GET /budgets/7/history': page([
      entry({ entity: 'ScheduledBill', entityId: 3, user: null, action: 'Created' }),
      entry({ entity: 'ExchangeRate', entityId: 31, action: 'Deleted', at: '2027-02-13T20:30:00Z' }),
      entry({ entity: 'Bill', entityId: 12, action: 'Updated', user: { userId: 2, displayName: 'Luis' } }),
    ]),
  });
  const rows = await screen.findAllByRole('row');
  expect(rows[1]).toHaveTextContent('Automatic');
  expect(rows[1]).toHaveTextContent('Created scheduled bill 3');
  expect(rows[1]).toHaveTextContent('Feb 14, 2027');
  expect(rows[2]).toHaveTextContent('Ana');
  expect(rows[2]).toHaveTextContent('Deleted exchange rate 31');
  expect(rows[3]).toHaveTextContent('Luis');
  expect(rows[3]).toHaveTextContent('Changed bill 12');
});

it('opens a before and after table for a change', async () => {
  const { user } = renderApp(at, {
    'GET /budgets/7/history': page([entry({ action: 'Updated', changes: { merchant: ['La Colonia', 'Pali'], date: ['2027-02-01', '2027-02-03'], description: [null, 'Semana'] } })]),
  });
  const row = await screen.findByRole('row', { name: /Changed bill 12/ });
  const table = within(row).getByRole('table');
  expect(table).not.toBeVisible();
  await user.click(within(row).getByText('See changes'));
  expect(table).toBeVisible();
  const merchant = within(table).getByRole('row', { name: /Merchant/ });
  expect(merchant).toHaveTextContent('La Colonia');
  expect(merchant).toHaveTextContent('Pali');
  expect(within(table).getByRole('row', { name: /Date/ })).toHaveTextContent('Feb 1, 2027');
  expect(within(table).getByRole('row', { name: /Description/ })).toHaveTextContent('Semana');
});

it('shows the lines of a bill before and after, by envelope', async () => {
  const { user } = renderApp(at, {
    'GET /budgets/7/history': page([entry({ action: 'Updated', changes: { total: [30, 40], lines: [[line(21, 30)], [line(21, 30), line(12, 10)]] } })]),
  });
  const row = await screen.findByRole('row', { name: /Changed bill 12/ });
  await user.click(within(row).getByText('See changes'));
  const lines = within(row).getByRole('row', { name: /Lines/ });
  expect(lines).toHaveTextContent('Supermercado: 30');
  expect(lines).toHaveTextContent('Luz: 10');
});

it('shows only the values a created or deleted row had', async () => {
  const { user } = renderApp(at, { 'GET /budgets/7/history': page([entry({ entity: 'PoolEntry', entityId: 4, changes: { description: 'Salario', amount: 2000, archived: false } })]) });
  const row = await screen.findByRole('row', { name: /Created pool entry 4/ });
  await user.click(within(row).getByText('See changes'));
  expect(within(row).getByRole('row', { name: /Amount/ })).toHaveTextContent('2000');
  expect(within(row).getByRole('row', { name: /Archived/ })).toHaveTextContent('No');
});

it('says how often a scheduled bill repeats as its form does', async () => {
  const { user } = renderApp(at, { 'GET /budgets/7/history': page([entry({ entity: 'ScheduledBill', entityId: 3, action: 'Updated', changes: { frequency: ['Monthly', 'EveryTwoWeeks'] } })]) });
  const row = await screen.findByRole('row', { name: /Changed scheduled bill 3/ });
  await user.click(within(row).getByText('See changes'));
  expect(within(row).getByRole('row', { name: /Frequency/ })).toHaveTextContent('Every monthEvery 2 weeks');
});

it('still lists an entry whose changes it cannot read', async () => {
  renderApp(at, { 'GET /budgets/7/history': page([entry({ changes: null }), entry({ entityId: 13, changes: 'odd' })]) });
  expect(await screen.findByRole('row', { name: /Created bill 12/ })).toBeInTheDocument();
  expect(screen.getByRole('row', { name: /Created bill 13/ })).toBeInTheDocument();
});

it('filters by entity and by dates, and pages', async () => {
  const { user, sent } = renderApp(at, { 'GET /budgets/7/history': page([entry({})], 120) });
  await screen.findByRole('row', { name: /Created bill 12/ });
  await user.click(screen.getByRole('combobox', { name: 'What changed' }));
  await user.click(await screen.findByRole('option', { name: 'Scheduled bill' }));
  await waitFor(() => expect(sent.at(-1)!.query).toMatchObject({ entity: 'ScheduledBill', page: '1' }));
  await user.type(screen.getByLabelText('From'), '2027-02-01');
  await user.type(screen.getByLabelText('To'), '2027-02-28');
  await waitFor(() => expect(sent.at(-1)!.query).toMatchObject({ entity: 'ScheduledBill', from: '2027-02-01', to: '2027-02-28' }));
  await user.click(screen.getByRole('button', { name: 'Next' }));
  await waitFor(() => expect(sent.at(-1)!.query).toMatchObject({ page: '2', from: '2027-02-01' }));
});

it('says what the API answered when the history cannot be read', async () => {
  renderApp(at, { 'GET /budgets/7/history': problem(400, 'From must be less than or equal to To') });
  expect(await screen.findByRole('alert')).toHaveTextContent('From must be less than or equal to To');
});
