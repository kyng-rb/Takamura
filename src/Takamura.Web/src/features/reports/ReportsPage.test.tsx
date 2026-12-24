import { screen, waitFor } from '@testing-library/react';
import { expect, it } from 'vitest';
import type { Schemas } from '../../api/client';
import { renderApp } from '../../test/render';

const at = '/budgets/7/reports?month=2027-02';
const total = { poolIn: 2000, poolOut: 0, monthBudget: 1600, missingRateBills: 0 };
const spending: Schemas['MonthlySpending'] = {
  currency: 'USD', months: ['2027-01', '2027-02'],
  rows: [{ group: { id: 1, name: 'Vivienda' }, type: null, cells: [{ assigned: 960, spent: 940 }, { assigned: 960, spent: 980 }], averageSpent: 960, averageAssigned: 960 }],
  totals: [{ ...total, month: '2027-01', assigned: 1500, spent: 1400 }, { ...total, month: '2027-02', assigned: 1510, spent: 1130 }],
};
const sums = { carriedIntoYear: 100, assignedYtd: 3010, spentYtd: 2530, availableAtEnd: 580 };
const year: Schemas['YearToDateReport'] = {
  currency: 'USD', year: 2027, throughMonth: 2, byType: [], totals: sums, poolInYtd: 4000, poolOutYtd: 0, monthBudgetYtd: 3200, poolAtEnd: 900,
  categories: [{ categoryId: 1, category: 'Vivienda', subtotal: sums, subCategories: [{ ...sums, subCategoryId: 11, subCategory: 'Hipoteca', type: 'Regular', archived: false }] }],
};
const answers = { 'GET /budgets/7/monthly-spending': spending, 'GET /budgets/7/year-to-date': year };

it('compares spending month by month and leads to the bills behind a figure', async () => {
  const { sent } = renderApp(at, answers);
  const row = await screen.findByRole('row', { name: /Vivienda/ });
  expect(row).toHaveTextContent('$940.00');
  expect(row).toHaveTextContent('$960.00');
  expect(screen.getByRole('link', { name: 'Vivienda, February 2027: $980.00' })).toHaveAttribute('href', '/budgets/7/bills?month=2027-02&categoryId=1');
  expect(sent.find((one) => one.path.endsWith('monthly-spending'))!.query).toEqual({ fromYear: '2026', fromMonth: '9', toYear: '2027', toMonth: '2', groupBy: 'category' });
});

it('asks for another grouping', async () => {
  const { user, sent } = renderApp(at, answers);
  await screen.findByRole('row', { name: /Vivienda/ });
  await user.click(screen.getByRole('radio', { name: 'Subcategories' }));
  await waitFor(() => expect(sent.at(-1)!.query).toMatchObject({ groupBy: 'subcategory' }));
});

it('adds up the year', async () => {
  const { user } = renderApp(at, answers);
  await user.click(await screen.findByRole('tab', { name: 'Year to date' }));
  expect(await screen.findByRole('row', { name: /Hipoteca/ })).toHaveTextContent('$2,530.00');
});

it('hides the subcategories of one category or of all of them', async () => {
  const { user } = renderApp(`${at}&tab=year`, answers);
  const category = await screen.findByRole('button', { name: 'Vivienda' });
  expect(category).toHaveAttribute('aria-expanded', 'true');
  await user.click(category);
  expect(category).toHaveAttribute('aria-expanded', 'false');
  expect(screen.queryByRole('row', { name: /Hipoteca/ })).not.toBeInTheDocument();
  expect(screen.getByRole('row', { name: /Vivienda/ })).toHaveTextContent('$2,530.00');
  await user.click(screen.getByRole('button', { name: 'Expand all' }));
  expect(screen.getByRole('row', { name: /Hipoteca/ })).toBeInTheDocument();
  await user.click(screen.getByRole('button', { name: 'Collapse all' }));
  expect(screen.queryByRole('row', { name: /Hipoteca/ })).not.toBeInTheDocument();
});

it('switches the year between the table and a chart', async () => {
  const overspent = { carriedIntoYear: 100, assignedYtd: 500, spentYtd: 650, availableAtEnd: -50 };
  const { user } = renderApp(`${at}&tab=year`, { ...answers, 'GET /budgets/7/year-to-date': { ...year, categories: [...year.categories, { categoryId: 2, category: 'Comida', subtotal: overspent, subCategories: [] }] } });
  await user.click(await screen.findByRole('radio', { name: 'Chart' }));
  expect(await screen.findByRole('img', { name: 'Vivienda, Spent $2,530.00, Assigned and from before $3,110.00' })).toBeInTheDocument();
  expect(screen.getByRole('img', { name: /Comida.*Over by \$50\.00/ })).toBeInTheDocument();
  expect(screen.queryByRole('table')).not.toBeInTheDocument();
  await user.click(screen.getByRole('radio', { name: 'Table' }));
  expect(await screen.findByRole('row', { name: /Hipoteca/ })).toBeInTheDocument();
});

it('charts the year by subcategory', async () => {
  const { user } = renderApp(`${at}&tab=year&view=chart`, answers);
  await user.click(await screen.findByRole('radio', { name: 'Subcategories' }));
  expect(await screen.findByRole('img', { name: /^Vivienda, Hipoteca, Spent/ })).toBeInTheDocument();
});
