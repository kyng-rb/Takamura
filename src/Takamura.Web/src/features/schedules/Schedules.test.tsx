import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import type { Schemas } from '../../api/client';
import { budget, problem, renderApp, status } from '../../test/render';

const at = '/budgets/7/schedules';
const line = { position: 1, subCategoryId: 12, subCategory: 'Luz', description: null, quantity: null, amount: 700 };
const claro: Schemas['ScheduledBillItem'] = {
  id: 3, merchant: 'Claro', description: 'Internet y teléfono', currency: 'NIO', originalTotal: 1000, frequency: 'Monthly', dayOfMonth: 5, startDate: '2027-01-05', endDate: null, nextDate: '2027-03-05',
  state: 'Active', lastError: null, author: { userId: 1, displayName: 'Ana' }, rowVersion: 's3',
  lines: [line, { ...line, position: 2, subCategoryId: 21, subCategory: 'Supermercado', amount: 300 }],
};
const hipoteca: Schemas['ScheduledBillItem'] = {
  ...claro, id: 4, merchant: 'Hipoteca', description: 'Cuota', currency: 'USD', originalTotal: 900, dayOfMonth: 0, endDate: '2030-01-31', nextDate: '2027-02-28',
  lines: [{ ...line, subCategoryId: 11, subCategory: 'Hipoteca', amount: 900 }], rowVersion: 's4',
};
const paused: Schemas['ScheduledBillItem'] = { ...claro, id: 5, merchant: 'Netflix', state: 'Paused', lastError: 'A line is on an archived subcategory', rowVersion: 's5' };

it('lists each schedule with its day, amount, envelopes and next date', async () => {
  renderApp(at, { 'GET /budgets/7/scheduled-bills': [claro, hipoteca] });
  const first = await screen.findByRole('row', { name: /Claro/ });
  expect(first).toHaveTextContent('Day 5 of each month');
  expect(first).toHaveTextContent('C$1,000.00');
  expect(first).toHaveTextContent('Luz, Supermercado');
  expect(first).toHaveTextContent('Mar 5, 2027');
  expect(first).toHaveTextContent('Active');
  const second = screen.getByRole('row', { name: /Hipoteca/ });
  expect(second).toHaveTextContent('Last day of each month');
  expect(second).toHaveTextContent('$900.00');
});

it('shows why a paused schedule stopped, first, and resumes it saying what that does', async () => {
  const { user, writes } = renderApp(at, { 'GET /budgets/7/scheduled-bills': [claro, paused], 'PATCH /scheduled-bills/5': { ...paused, state: 'Active', lastError: null } });
  const rows = await screen.findAllByRole('row');
  expect(rows[1]).toHaveTextContent('Netflix');
  expect(rows[1]).toHaveTextContent('Paused');
  expect(rows[1]).toHaveTextContent('A line is on an archived subcategory');
  expect(rows[1]).toHaveTextContent('Bills missed while it was paused are not recorded');
  await user.click(screen.getByRole('button', { name: 'Resume Netflix' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'PATCH', path: '/scheduled-bills/5', ifMatch: '"s5"', body: {} }]));
});

it('schedules a bill in córdobas for the last day of the month', async () => {
  const { user, writes } = renderApp(at, { 'GET /budgets/7/scheduled-bills': [], 'POST /budgets/7/scheduled-bills': status(201, claro) });
  await user.click(await screen.findByRole('button', { name: 'New scheduled bill' }));
  const form = await screen.findByRole('dialog', { name: 'New scheduled bill' });
  await user.type(within(form).getByRole('combobox', { name: 'Merchant' }), 'Claro');
  await user.type(within(form).getByRole('textbox', { name: 'Description' }), 'Internet');
  await user.click(within(form).getByText('Córdobas'));
  await user.click(within(form).getByRole('combobox', { name: 'Subcategory' }));
  await user.click(await screen.findByRole('option', { name: 'Luz' }));
  await user.type(within(form).getByRole('textbox', { name: 'Amount' }), '1000');
  await user.click(within(form).getByRole('combobox', { name: 'Day of month' }));
  await user.click(await screen.findByRole('option', { name: 'Last day' }));
  await user.clear(within(form).getByLabelText('Start date'));
  await user.type(within(form).getByLabelText('Start date'), '2027-03-01');
  await user.click(within(form).getByRole('button', { name: 'Save schedule' }));
  await waitFor(() => expect(writes()).toHaveLength(1));
  expect(writes()[0]).toMatchObject({
    method: 'POST', path: '/budgets/7/scheduled-bills', ifMatch: null,
    body: { merchant: 'Claro', description: 'Internet', currency: 'NIO', frequency: 'Monthly', dayOfMonth: 0, startDate: '2027-03-01', endDate: null, lines: [{ subCategoryId: 12, amount: 1000 }] },
  });
});

it.each<[string, Partial<Schemas['ScheduledBillItem']>]>([
  ['Once', { frequency: 'Once' }],
  ['Every week on Friday', { frequency: 'Weekly' }],
  ['Every 2 weeks on Friday', { frequency: 'EveryTwoWeeks' }],
  ['Every 6 months from Jan 15, 2027', { frequency: 'EverySixMonths' }],
  ['Every year on Jan 15', { frequency: 'Yearly' }],
])('says a schedule repeats "%s"', async (words, part) => {
  renderApp(at, { 'GET /budgets/7/scheduled-bills': [{ ...claro, dayOfMonth: null, startDate: '2027-01-15', ...part }] });
  expect(within(await screen.findByRole('row', { name: /Claro/ })).getByText(words)).toBeInTheDocument();
});

it('asks only for what each period needs, and sends no day or end date for a bill that happens once', async () => {
  const { user, writes } = renderApp(at, { 'GET /budgets/7/scheduled-bills': [hipoteca], 'PATCH /scheduled-bills/4': hipoteca });
  await user.click(await screen.findByRole('button', { name: 'Edit scheduled bill from Hipoteca' }));
  const form = within(await screen.findByRole('dialog', { name: 'Edit scheduled bill' }));
  const repeat = async (name: string) => {
    await user.click(form.getByRole('combobox', { name: 'Repeats' }));
    await user.click(await screen.findByRole('option', { name }));
  };
  expect(form.getByRole('combobox', { name: 'Repeats' })).toHaveValue('Every month');
  await repeat('Every 2 weeks');
  expect(form.queryByRole('combobox', { name: 'Day of month' })).not.toBeInTheDocument();
  expect(form.getByLabelText('First date')).toHaveValue('2027-01-05');
  expect(form.getByLabelText('End date (optional)')).toBeInTheDocument();
  await repeat('Once');
  expect(form.getByLabelText('Date')).toHaveValue('2027-01-05');
  expect(form.queryByLabelText('End date (optional)')).not.toBeInTheDocument();
  await user.click(form.getByRole('button', { name: 'Save schedule' }));
  await waitFor(() => expect(writes()).toMatchObject([{ body: { frequency: 'Once', dayOfMonth: null, startDate: '2027-01-05', endDate: null } }]));
});

it('says a paused bill that happens once is recorded on its date when it resumes', async () => {
  renderApp(at, { 'GET /budgets/7/scheduled-bills': [{ ...paused, frequency: 'Once', dayOfMonth: null }] });
  const row = await screen.findByRole('row', { name: /Netflix/ });
  expect(row).toHaveTextContent('Resuming records it on its date');
  expect(row).not.toHaveTextContent('Bills missed while it was paused are not recorded');
});

it('edits a schedule in the currency it is paid and cannot promise to remove its end date', async () => {
  const { user, writes } = renderApp(at, { 'GET /budgets/7/scheduled-bills': [hipoteca], 'PATCH /scheduled-bills/4': hipoteca });
  await user.click(await screen.findByRole('button', { name: 'Edit scheduled bill from Hipoteca' }));
  const form = await screen.findByRole('dialog', { name: 'Edit scheduled bill' });
  expect(within(form).getByRole('combobox', { name: 'Day of month' })).toHaveValue('Last day');
  expect(form).toHaveTextContent('An end date can be moved, but not removed');
  const amount = within(form).getByRole('textbox', { name: 'Amount' });
  await user.clear(amount);
  await user.type(amount, '950');
  await user.click(within(form).getByRole('button', { name: 'Save schedule' }));
  await waitFor(() => expect(writes()).toHaveLength(1));
  expect(writes()[0]).toMatchObject({ method: 'PATCH', path: '/scheduled-bills/4', ifMatch: '"s4"', body: { merchant: 'Hipoteca', currency: 'USD', dayOfMonth: 0, endDate: '2030-01-31', lines: [{ subCategoryId: 11, amount: 950 }] } });
});

it('deletes a schedule after saying its bills stay', async () => {
  const { user, writes } = renderApp(at, { 'GET /budgets/7/scheduled-bills': [claro], 'DELETE /scheduled-bills/3': status(204) });
  await user.click(await screen.findByRole('button', { name: 'Edit scheduled bill from Claro' }));
  await user.click(await screen.findByRole('button', { name: 'Delete' }));
  expect(await screen.findByText(/Bills it already recorded stay/)).toBeInTheDocument();
  await user.click(screen.getByRole('button', { name: 'Delete schedule' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'DELETE', path: '/scheduled-bills/3', ifMatch: '"s3"' }]));
});

it('shows what the API answered when a schedule is not valid', async () => {
  const { user } = renderApp(at, { 'GET /budgets/7/scheduled-bills': [claro], 'PATCH /scheduled-bills/3': problem(400, 'End date must be on or after the start date') });
  await user.click(await screen.findByRole('button', { name: 'Edit scheduled bill from Claro' }));
  await user.click(await screen.findByRole('button', { name: 'Save schedule' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('End date must be on or after the start date');
});

it('lets a viewer read the schedules and nothing else', async () => {
  renderApp(at, { 'GET /budgets/7': { ...budget, role: 'Viewer' }, 'GET /budgets/7/scheduled-bills': [claro, paused] });
  await screen.findByRole('row', { name: /Claro/ });
  expect(screen.queryByRole('button', { name: 'New scheduled bill' })).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: 'Resume Netflix' })).not.toBeInTheDocument();
});
