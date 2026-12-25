import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import type { Schemas } from '../../api/client';
import { problem, renderApp, status, type Sent } from '../../test/render';

const at = '/budgets/7/funds?month=2027-02';
const fund: Schemas['SinkingFundMonth'] = {
  subCategoryId: 32, subCategory: 'Matrícula', targetAmount: 1200, startYear: 2027, startMonth: 1, dueYear: 2027, dueMonth: 12, recurrence: 'Yearly', available: 300, carriedIn: 200, assignedThisMonth: 100,
  monthsLeft: 10, remaining: 900, percent: 25, suggestedContribution: 90, evenSplit: 100, status: 'OnTrack', closedYear: null, closedMonth: null, rowVersion: 'f32',
};
const report = { currency: 'USD', year: 2027, month: 2, funds: [fund], totals: { targetAmount: 1200, available: 300, suggestedContribution: 90 } };
const without = { ...report, funds: [{ ...fund, targetAmount: null, startYear: null, startMonth: null, dueYear: null, dueMonth: null, recurrence: null, monthsLeft: null, remaining: null, percent: null, suggestedContribution: null, evenSplit: null, status: 'NoTarget', rowVersion: null }] };

it('shows how far each fund is and what it needs this month', async () => {
  renderApp(at, { 'GET /budgets/7/sinking-funds': report });
  const card = await screen.findByRole('button', { name: /Matrícula/ });
  for (const text of ['$300.00', 'of $1,200.00', 'December 2027', '$90.00', 'On track']) expect(card).toHaveTextContent(text);
});

it('gives a fund its first target', async () => {
  const { user, writes } = renderApp(at, { 'GET /budgets/7/sinking-funds': without, 'PUT /sinking-funds/32': status(201, {}) });
  await user.click(await screen.findByRole('button', { name: /Matrícula/ }));
  const form = await screen.findByRole('dialog', { name: 'Target for Matrícula' });
  await user.type(within(form).getByRole('textbox', { name: 'Target amount' }), '600');
  await user.click(within(form).getByRole('button', { name: /^Due month/ }));
  await user.click(await screen.findByRole('button', { name: 'Next year' }));
  await user.click(await screen.findByRole('button', { name: 'June 2028' }));
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes()[0]).toMatchObject({ method: 'PUT', path: '/sinking-funds/32', ifMatch: null, body: { targetAmount: 600, dueYear: 2028, dueMonth: 6, startYear: 2027, startMonth: 2, recurrence: 'Yearly' } }));
});

it('shows a paid cycle as history, and leads to the month its next target starts', async () => {
  const paid = { ...report, funds: [{ ...fund, closedYear: 2027, closedMonth: 2 }] };
  const { user, sent, writes } = renderApp(at, { 'GET /budgets/7/sinking-funds': (one: Sent) => (one.query.month === '2' ? paid : report) });
  const card = await screen.findByRole('button', { name: /Matrícula/ });
  expect(card).toHaveTextContent('Paid in February 2027');
  expect(card).not.toHaveTextContent('Suggested this month');
  await user.click(card);
  const dialog = await screen.findByRole('dialog', { name: 'Matrícula was paid' });
  expect(within(dialog).queryByRole('textbox')).not.toBeInTheDocument();
  expect(within(dialog).queryByRole('button', { name: 'Save' })).not.toBeInTheDocument();
  await user.click(within(dialog).getByRole('button', { name: 'Go to March 2027' }));
  await waitFor(() => expect(sent.at(-1)!.query).toMatchObject({ year: '2027', month: '3' }));
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  expect(writes()).toEqual([]);
});

it('saves again with the latest version after someone else changed the target', async () => {
  let version = 'f32';
  const { user, writes } = renderApp(at, {
    'GET /budgets/7/sinking-funds': () => status(200, { ...report, funds: [{ ...fund, rowVersion: version }] }),
    'PUT /sinking-funds/32': (one: Sent) => {
      if (one.ifMatch === '"new"') return status(200, {});
      version = 'new';
      return problem(412, 'Sinking-fund target was changed by someone else');
    },
  });
  await user.click(await screen.findByRole('button', { name: /Matrícula/ }));
  await user.click(await screen.findByRole('button', { name: 'Save' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Save again to replace it with what you see here');
  await user.click(screen.getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes().map((one) => one.ifMatch)).toEqual(['"f32"', '"new"']));
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
});

it('closes a cycle that was paid and shows why it could not', async () => {
  const { user, writes } = renderApp(at, { 'GET /budgets/7/sinking-funds': report, 'POST /sinking-funds/32/close-cycle': problem(400, 'Paid month must be within 3 months of the due month') });
  await user.click(await screen.findByRole('button', { name: /Matrícula/ }));
  await user.click(await screen.findByRole('button', { name: 'It was paid' }));
  await user.click(await screen.findByRole('button', { name: 'Close cycle' }));
  await waitFor(() => expect(writes()[0]).toMatchObject({ ifMatch: '"f32"', body: { paidYear: 2027, paidMonth: 2 } }));
  expect(await screen.findByText('Paid month must be within 3 months of the due month')).toBeInTheDocument();
});
