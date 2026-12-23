import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import { renderApp, status } from '../../test/render';

const at = '/budgets/7/pool?month=2027-02';
const entries = {
  currency: 'USD', page: 1, pageSize: 50, totalCount: 2, totalIn: 2000, totalOut: 40,
  items: [
    { id: 1, date: '2027-02-01', description: 'Salario', amount: 2000, createdBy: { userId: 1, displayName: 'Ana' }, rowVersion: 'p1' },
    { id: 2, date: '2027-02-02', description: 'Comisión', amount: -40, createdBy: null, rowVersion: 'p2' },
  ],
};
const answers = { 'GET /budgets/7/pool-entries': entries };

it('shows the balance and what came in and out', async () => {
  renderApp(at, answers);
  expect(await screen.findByRole('heading', { level: 1, name: '$900.00 in the pool' })).toBeInTheDocument();
  expect(await screen.findByRole('row', { name: /Salario/ })).toHaveTextContent('+$2,000.00');
  expect(screen.getByRole('row', { name: /Comisión/ })).toHaveTextContent('−$40.00');
});

it('records money that left the pool as a negative amount', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'POST /budgets/7/pool-entries': status(201, {}) });
  await user.click(await screen.findByRole('button', { name: 'Add money' }));
  const form = await screen.findByRole('dialog', { name: 'New pool entry' });
  await user.click(within(form).getByRole('radio', { name: 'Money out' }));
  await user.type(within(form).getByRole('textbox', { name: 'Amount' }), '25.5');
  await user.type(within(form).getByRole('textbox', { name: 'Description' }), 'Retiro');
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes()[0]?.body).toMatchObject({ amount: -25.5, description: 'Retiro' }));
});

it('corrects an entry keeping its direction and sending its version', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'PATCH /pool-entries/2': {} });
  await user.click(await screen.findByRole('button', { name: /Open Comisión/ }));
  const form = await screen.findByRole('dialog', { name: 'Edit pool entry' });
  expect(within(form).getByRole('radio', { name: 'Money out' })).toBeChecked();
  const amount = within(form).getByRole('textbox', { name: 'Amount' });
  await user.clear(amount);
  await user.type(amount, '41');
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes()[0]).toMatchObject({ method: 'PATCH', path: '/pool-entries/2', ifMatch: '"p2"', body: { amount: -41, date: '2027-02-02' } }));
});
