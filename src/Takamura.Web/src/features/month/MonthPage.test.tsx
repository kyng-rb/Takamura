import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import { month, problem, renderApp, status } from '../../test/render';

const at = '/budgets/7?month=2027-02';
const saved = { currency: 'USD', year: 2027, month: 2, allocations: [], leftToAssign: 40, warnings: [] };

it('says how much is left to assign and what each envelope has', async () => {
  renderApp(at);
  expect(await screen.findByRole('heading', { level: 1, name: '$90.00 left to assign' })).toBeInTheDocument();
  expect(await screen.findByRole('button', { name: /Supermercado.*\$250\.00/ })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: /Luz.*−\$15\.00.*Overspent/ })).toBeInTheDocument();
});

it('assigns to several envelopes at once, sending only what changed with its version', async () => {
  const { user, writes } = renderApp(at, { 'PUT /budgets/7/allocations': saved });
  await user.click(await screen.findByRole('button', { name: 'Assign money' }));
  const form = await screen.findByRole('dialog', { name: /Assign February 2027/ });
  const field = await within(form).findByLabelText('Supermercado');
  await user.clear(field);
  await user.type(field, '450');
  expect(within(form).getByText('$40.00 left to assign')).toBeInTheDocument();
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes()).toHaveLength(1));
  expect(writes()[0]!.body).toEqual({ year: 2027, month: 2, allocations: [{ subCategoryId: 21, amount: 450, description: null, rowVersion: 'a21' }] });
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
});

it('keeps a note with an assignment', async () => {
  const { user, writes } = renderApp(at, { 'PUT /budgets/7/allocations': saved });
  await user.click(await screen.findByRole('button', { name: 'Assign money' }));
  const form = await screen.findByRole('dialog', { name: /Assign February 2027/ });
  await user.type(await within(form).findByRole('textbox', { name: 'Note for Supermercado' }), 'Feria');
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes()).toHaveLength(1));
  expect(writes()[0]!.body).toEqual({ year: 2027, month: 2, allocations: [{ subCategoryId: 21, amount: 400, description: 'Feria', rowVersion: 'a21' }] });
});

it('copies the month chosen, with sinking funds as chosen', async () => {
  const { user, writes } = renderApp(at, { 'POST /budgets/7/copy-allocations': { created: [], skipped: [], monthBudget: 0, leftToAssign: 0 } });
  await user.click(await screen.findByRole('button', { name: 'Copy a month' }));
  const form = await screen.findByRole('dialog', { name: 'Copy into February 2027' });
  await user.click(within(form).getByRole('button', { name: 'Copy from: January 2027' }));
  await user.click(await screen.findByRole('button', { name: 'Previous year' }));
  await user.click(screen.getByRole('button', { name: 'December 2026' }));
  await user.click(within(form).getByRole('combobox', { name: 'Sinking funds' }));
  await user.click(await screen.findByRole('option', { name: 'The amount they had' }));
  await user.click(within(form).getByRole('button', { name: 'Copy' }));
  await waitFor(() => expect(writes()).toHaveLength(1));
  expect(writes()[0]!.body).toEqual({ fromYear: 2026, fromMonth: 12, toYear: 2027, toMonth: 2, sinkingFunds: 'Copy' });
});

it('covers an overspent envelope from another one in a single change', async () => {
  const { user, writes } = renderApp(at, { 'PUT /budgets/7/allocations': saved });
  await user.click(await screen.findByRole('button', { name: 'Cover it' }));
  const form = await screen.findByRole('dialog', { name: /Cover Luz/ });
  expect(within(form).getByLabelText('Amount')).toHaveValue('$15.00');
  await user.click(within(form).getByRole('radio', { name: /Supermercado/ }));
  await user.click(within(form).getByRole('button', { name: 'Cover' }));
  await waitFor(() => expect(writes()).toHaveLength(1));
  expect(writes()[0]!.body).toEqual({
    year: 2027, month: 2,
    allocations: [
      { subCategoryId: 12, amount: 75, description: null, rowVersion: 'a12' },
      { subCategoryId: 21, amount: 385, description: null, rowVersion: 'a21' },
    ],
  });
});

it('covers from what is left to assign without touching another envelope', async () => {
  const { user, writes } = renderApp(at, { 'PUT /budgets/7/allocations': saved });
  await user.click(await screen.findByRole('button', { name: 'Cover it' }));
  const form = await screen.findByRole('dialog', { name: /Cover Luz/ });
  await user.click(within(form).getByRole('button', { name: 'Cover' }));
  await waitFor(() => expect(writes()[0]?.body).toMatchObject({ allocations: [{ subCategoryId: 12, amount: 75 }] }));
});

it('shows every error the API answers and keeps what was typed', async () => {
  const { user } = renderApp(at, { 'PUT /budgets/7/allocations': problem(400, 'Not enough left to assign', 'Amount is too big') });
  await user.click(await screen.findByRole('button', { name: 'Assign money' }));
  const form = await screen.findByRole('dialog');
  const field = await within(form).findByLabelText('Supermercado');
  await user.clear(field);
  await user.type(field, '9000');
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  const alert = await within(form).findByRole('alert');
  expect(alert).toHaveTextContent('Not enough left to assign');
  expect(alert).toHaveTextContent('Amount is too big');
  expect(field).toHaveValue('$9,000');
});

it('sets the first budget of a month without a version', async () => {
  const none = { ...month, month: { ...month.month, monthBudgetId: null, monthBudget: 0, allocated: 0, leftToAssign: 0, state: 'NotSet', rowVersion: null } };
  const { user, writes } = renderApp(at, { 'GET /budgets/7/months': none, 'PUT /budgets/7/months': status(201, {}) });
  await user.click(await screen.findByRole('button', { name: 'Set month budget' }));
  const form = await screen.findByRole('dialog', { name: /Budget for February 2027/ });
  await user.type(within(form).getByLabelText('Month budget'), '1200.50');
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes()).toHaveLength(1));
  expect(writes()[0]).toMatchObject({ body: { year: 2027, month: 2, amount: 1200.5 }, ifMatch: null });
});

it('closes the month only after asking, with its version', async () => {
  const { user, writes } = renderApp(at, { 'POST /months/70/close': {} });
  await user.click(await screen.findByRole('button', { name: 'Close month' }));
  expect(writes()).toEqual([]);
  await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Close month' }));
  await waitFor(() => expect(writes()[0]).toMatchObject({ path: '/months/70/close', ifMatch: '"m70"' }));
});

it('lets a closed month move money but not change its budget (DEC-020)', async () => {
  renderApp(at, { 'GET /budgets/7/months': { ...month, month: { ...month.month, state: 'Closed', closedAt: '2027-03-01T10:00:00Z' } } });
  expect(await screen.findByRole('button', { name: 'Reopen month' })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Move money' })).toBeInTheDocument();
  expect(await screen.findByRole('button', { name: 'Cover it' })).toBeInTheDocument();
  for (const name of ['Change budget', 'Close month', /^Copy/]) expect(screen.queryByRole('button', { name })).not.toBeInTheDocument();
});

it('lists the health checks that need attention', async () => {
  renderApp(at);
  const health = await screen.findByRole('region', { name: 'Month check' });
  await waitFor(() => expect(health).toHaveTextContent('1 envelope is overspent'));
  expect(health).toHaveTextContent('Luz');
});
