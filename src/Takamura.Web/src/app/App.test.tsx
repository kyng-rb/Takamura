import { screen, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import { renderApp, status, budget } from '../test/render';

const none = { carriedIntoYear: 0, assignedYtd: 0, spentYtd: 0, availableAtEnd: 0 };
const yearToDate = {
  currency: 'USD', year: 2027, throughMonth: 2, byType: [], totals: none, poolInYtd: 0, poolOutYtd: 0, monthBudgetYtd: 0, poolAtEnd: 0,
  categories: [{ categoryId: 1, category: 'Vivienda', subtotal: none, subCategories: [] }],
};

it('opens a budget on its year to date, charted by subcategory', async () => {
  const { user } = renderApp('/', { 'GET /budgets/7/year-to-date': yearToDate });
  await user.click(await screen.findByRole('link', { name: /Casa 2027/ }));
  expect(await screen.findByRole('tab', { name: 'Year to date' })).toHaveAttribute('aria-selected', 'true');
  expect(await screen.findByRole('radio', { name: 'Chart' })).toBeChecked();
  expect(screen.getByRole('radio', { name: 'Subcategories' })).toBeChecked();
  expect(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'Month' })).toHaveAttribute('href', '/budgets/7');
  expect(screen.getByRole('banner')).toHaveTextContent('Casa 2027');
});

it('asks to sign in again when the API no longer accepts the token', async () => {
  renderApp('/', { 'GET /budgets': status(401) });
  expect(await screen.findByLabelText('Access token')).toBeInTheDocument();
});

it('keeps the month while moving between screens', async () => {
  const { user, sent } = renderApp('/budgets/7?month=2027-02', { 'GET /budgets/7/bills': { currency: 'USD', items: [], page: 1, pageSize: 50, totalCount: 0, spent: 0 } });
  await screen.findByRole('heading', { level: 1, name: /left to assign/ });
  await user.click(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'Bills' }));
  await screen.findByRole('heading', { level: 1, name: /Bills/ });
  expect(sent.find((one) => one.path === '/budgets/7/bills')?.query).toMatchObject({ from: '2027-02-01', to: '2027-02-28' });
});

it('hides what a viewer cannot do', async () => {
  renderApp('/budgets/7?month=2027-02', { 'GET /budgets/7': { ...budget, role: 'Viewer' } });
  await screen.findByRole('heading', { level: 1, name: /left to assign/ });
  for (const name of ['Add bill', 'Assign money', 'Close month', 'Cover it']) expect(screen.queryByRole('button', { name })).not.toBeInTheDocument();
});

it('changes the color profile and remembers it', async () => {
  const { user } = renderApp('/settings');
  await user.click(await screen.findByRole('radio', { name: /Pine/ }));
  expect(document.documentElement).toHaveAttribute('data-palette', 'pine');
  expect(document.documentElement).toHaveAttribute('data-mantine-color-scheme', 'dark');
  expect(localStorage.getItem('takamura-palette')).toContain('pine');
});
