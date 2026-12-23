import { screen, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import { renderApp, status, budget } from '../test/render';

it('shows my budgets and opens one', async () => {
  const { user } = renderApp('/');
  await user.click(await screen.findByRole('link', { name: /Casa 2027/ }));
  expect(await screen.findByRole('heading', { level: 1, name: /left to assign/ })).toBeInTheDocument();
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
