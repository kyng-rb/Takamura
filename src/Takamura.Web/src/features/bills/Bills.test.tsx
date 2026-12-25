import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import type { Schemas } from '../../api/client';
import { problem, renderApp, status } from '../../test/render';

const at = '/budgets/7/bills?month=2027-02';
const item: Schemas['BillListItem'] = { id: 5, date: '2027-02-03', merchant: 'La Colonia', description: 'Compra', originalCurrency: 'NIO', originalTotal: 3660, total: 100, amount: 100, missingRate: false, lineCount: 2, createdBy: { userId: 1, displayName: 'Ana' }, rowVersion: 'v5' };
const list = { currency: 'USD', items: [item], page: 1, pageSize: 50, totalCount: 1, spent: 100 };
const line = { position: 1, subCategoryId: 21, subCategory: 'Supermercado', categoryId: 2, category: 'Comida', description: null, quantity: null, amount: 80, originalAmount: 2928 };
const detail: Schemas['BillDetail'] = {
  id: 5, date: '2027-02-03', merchant: 'La Colonia', description: 'Compra', currency: 'USD', originalCurrency: 'NIO', originalTotal: 3660, total: 100, missingRate: false, createdBy: null, rowVersion: 'v5',
  lines: [line, { ...line, position: 2, subCategoryId: 12, subCategory: 'Luz', categoryId: 1, category: 'Vivienda', amount: 20, originalAmount: 732 }], images: [], bySubCategory: [], byCategory: [],
};
const answers = { 'GET /budgets/7/bills': list, 'GET /bills/5': detail };

async function choose(user: ReturnType<typeof renderApp>['user'], form: HTMLElement, label: string, option: string) {
  await user.click(within(form).getByRole('combobox', { name: label }));
  await user.click(await screen.findByRole('option', { name: option }));
}

it('lists the bills of the month in dollars and in what was paid', async () => {
  renderApp(at, answers);
  const row = await screen.findByRole('row', { name: /La Colonia/ });
  expect(row).toHaveTextContent('Feb 3, 2027');
  expect(row).toHaveTextContent('$100.00');
  expect(row).toHaveTextContent('C$3,660.00');
});

it('records a bill split in two lines', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'POST /budgets/7/bills': status(201, { warnings: ['Luz is overspent by $15.00'] }) });
  await screen.findByRole('row', { name: /La Colonia/ });
  await user.click(screen.getAllByRole('button', { name: 'Add bill' })[0]!);
  const form = await screen.findByRole('dialog', { name: 'New bill' });
  await user.type(within(form).getByRole('combobox', { name: 'Merchant' }), 'Mercado');
  await user.type(within(form).getByRole('textbox', { name: 'Description' }), 'Semana');
  await choose(user, form, 'Subcategory', 'Supermercado');
  await user.type(within(form).getByRole('textbox', { name: 'Amount' }), '30.25');
  await user.click(within(form).getByRole('button', { name: 'Split into another line' }));
  await choose(user, form, 'Subcategory, line 2', 'Luz');
  await user.type(within(form).getByRole('textbox', { name: 'Amount, line 2' }), '9.75');
  expect(form).toHaveTextContent('Total$40.00');
  await user.click(within(form).getByRole('button', { name: 'Save bill' }));
  await waitFor(() => expect(writes()).toHaveLength(1));
  expect(writes()[0]!.body).toMatchObject({
    merchant: 'Mercado', description: 'Semana', currency: 'USD',
    lines: [{ subCategoryId: 21, amount: 30.25, description: null, quantity: null }, { subCategoryId: 12, amount: 9.75, description: null, quantity: null }],
  });
  expect(await screen.findByText('Luz is overspent by $15.00')).toBeInTheDocument();
});

it('shows the merchants only after a click on the field', async () => {
  const { user } = renderApp(at, answers);
  await screen.findByRole('row', { name: /La Colonia/ });
  await user.click(screen.getAllByRole('button', { name: 'Add bill' })[0]!);
  const merchant = await screen.findByRole('combobox', { name: 'Merchant' });
  await waitFor(() => expect(merchant).toHaveFocus());
  expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
  await user.click(merchant);
  expect(await screen.findByRole('listbox')).toBeInTheDocument();
});

it('takes the detail and quantity of a bill with a single line', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'POST /budgets/7/bills': status(201, { warnings: [] }) });
  await screen.findByRole('row', { name: /La Colonia/ });
  await user.click(screen.getAllByRole('button', { name: 'Add bill' })[0]!);
  const form = await screen.findByRole('dialog', { name: 'New bill' });
  await user.type(within(form).getByRole('textbox', { name: 'Detail' }), 'Agua');
  await user.type(within(form).getByRole('textbox', { name: 'Quantity' }), '6');
  expect(within(form).queryByRole('button', { name: /Remove line/ })).not.toBeInTheDocument();
  await user.click(within(form).getByRole('button', { name: 'Save bill' }));
  await waitFor(() => expect(writes()[0]?.body).toMatchObject({ lines: [{ description: 'Agua', quantity: 6 }] }));
});

it('corrects a bill in the currency it was paid, with its version', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'PUT /bills/5': { warnings: [] } });
  await user.click(await screen.findByRole('button', { name: /Open bill from La Colonia/ }));
  const form = await screen.findByRole('dialog', { name: 'Edit bill' });
  const amount = await within(form).findByRole('textbox', { name: 'Amount, line 2' });
  expect(amount).toHaveValue('C$732.00');
  await user.clear(amount);
  await user.type(amount, '700');
  await user.click(within(form).getByRole('button', { name: 'Save bill' }));
  await waitFor(() => expect(writes()[0]).toMatchObject({ method: 'PUT', path: '/bills/5', ifMatch: '"v5"', body: { currency: 'NIO', date: '2027-02-03' } }));
  expect(writes()[0]!.body).toMatchObject({ lines: [{ amount: 2928 }, { amount: 700 }] });
});

it('deletes a bill after asking', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'DELETE /bills/5': status(204) });
  await user.click(await screen.findByRole('button', { name: /Open bill from La Colonia/ }));
  await user.click(await screen.findByRole('button', { name: 'Delete' }));
  await user.click(await screen.findByRole('button', { name: 'Delete bill' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'DELETE', path: '/bills/5', ifMatch: '"v5"' }]));
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
});

it('tells when someone else changed the bill first', async () => {
  const { user } = renderApp(at, { ...answers, 'PUT /bills/5': problem(412, 'The bill was changed by someone else') });
  await user.click(await screen.findByRole('button', { name: /Open bill from La Colonia/ }));
  await user.click(await screen.findByRole('button', { name: 'Save bill' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Save again to replace it with what you see here');
});

it('filters by subcategory and by text', async () => {
  const { user, sent } = renderApp(`${at}&subCategoryId=21`, answers);
  await screen.findByRole('row', { name: /La Colonia/ });
  expect(sent.find((one) => one.path === '/budgets/7/bills')!.query).toMatchObject({ subCategoryId: '21' });
  await user.type(screen.getByRole('textbox', { name: 'Search bills' }), 'gas');
  await waitFor(() => expect(sent.at(-1)!.query).toMatchObject({ search: 'gas', subCategoryId: '21' }));
});
