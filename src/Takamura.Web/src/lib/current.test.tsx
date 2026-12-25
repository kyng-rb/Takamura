import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import { budget, problem, renderApp, status, tree } from '../test/render';

const entry = { id: 2, date: '2027-02-02', description: 'Comisión', amount: -40, createdBy: null };
const schedule = {
  id: 3, merchant: 'Claro', description: 'Internet', currency: 'USD', originalTotal: 10, frequency: 'Monthly', dayOfMonth: 5, startDate: '2027-01-05', endDate: null, nextDate: '2027-03-05', state: 'Active', lastError: null,
  author: { userId: 1, displayName: 'Ana' }, lines: [{ position: 1, subCategoryId: 12, subCategory: 'Luz', description: null, quantity: null, amount: 10 }],
};
const paged = (items: unknown[]) => ({ currency: 'USD', page: 1, pageSize: 50, totalCount: 1, totalIn: 0, totalOut: 40, items });

type Case = { address: string; list: string; rows: (rowVersion: string) => unknown; open: RegExp; write: string; save: string };
const cases: [string, Case][] = [
  ['pool entry', { address: '/budgets/7/pool?month=2027-02', list: 'GET /budgets/7/pool-entries', rows: (rowVersion) => paged([{ ...entry, rowVersion }]), open: /Open Comisión/, write: 'PATCH /pool-entries/2', save: 'Save' }],
  ['scheduled bill', { address: '/budgets/7/schedules', list: 'GET /budgets/7/scheduled-bills', rows: (rowVersion) => [{ ...schedule, rowVersion }], open: /Edit scheduled bill from Claro/, write: 'PATCH /scheduled-bills/3', save: 'Save schedule' }],
  ['budget', { address: '/', list: 'GET /budgets', rows: (rowVersion) => [{ ...budget, rowVersion }], open: /Edit Casa 2027/, write: 'PATCH /budgets/7', save: 'Save' }],
  ['category', { address: '/budgets/7/categories', list: 'GET /budgets/7/categories', rows: (rowVersion) => tree.map((one) => ({ ...one, rowVersion })), open: /Edit Vivienda/, write: 'PATCH /categories/1', save: 'Save' }],
  ['subcategory', { address: '/budgets/7/categories', list: 'GET /budgets/7/categories', rows: (rowVersion) => tree.map((one) => ({ ...one, subCategories: one.subCategories.map((sub) => ({ ...sub, rowVersion })) })), open: /Edit Luz/, write: 'PATCH /subcategories/12', save: 'Save' }],
  ['exchange rate', { address: '/rates', list: 'GET /exchange-rates', rows: (rowVersion) => paged([{ date: '2027-02-10', rate: 36.6, rowVersion }]), open: /Edit rate of/, write: 'PUT /exchange-rates/2027-02-10', save: 'Save rate' }],
];

// C10: the first save is refused because someone else changed the row; the second one must carry the version read since then.
it.each(cases)('saves a %s again with its latest version after someone else changed it', async (_, { address, list, rows, open, write, save }) => {
  let version = 'old';
  const { user, writes } = renderApp(address, {
    [list]: () => rows(version),
    [write]: ({ ifMatch }: { ifMatch: string | null }) => {
      if (ifMatch === '"new"') return status(200, {});
      version = 'new';
      return problem(412, 'It was changed by someone else');
    },
  });
  await user.click(await screen.findByRole('button', { name: open }));
  const form = within(await screen.findByRole('dialog'));
  await user.click(form.getByRole('button', { name: save }));
  await form.findByRole('alert');
  await user.click(form.getByRole('button', { name: save }));
  await waitFor(() => expect(writes().map((one) => one.ifMatch)).toEqual(['"old"', '"new"']));
});
