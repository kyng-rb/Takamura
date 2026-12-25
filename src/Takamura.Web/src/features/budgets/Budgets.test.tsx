import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import { budget, renderApp, status } from '../../test/render';

it('changes the healthy range of a budget', async () => {
  const { user, writes } = renderApp('/', { 'PATCH /budgets/7': { ...budget, healthyRangePercent: 5 } });
  await user.click(await screen.findByRole('button', { name: 'Edit Casa 2027' }));
  const form = await screen.findByRole('dialog', { name: 'Edit Casa 2027' });
  const range = within(form).getByRole('textbox', { name: 'Healthy range' });
  expect(range).toHaveValue('2%');
  await user.clear(range);
  await user.type(range, '5');
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'PATCH', path: '/budgets/7', body: { healthyRangePercent: 5 } }]));
});

it('opens the settings of a budget from inside it, for its owner', async () => {
  const { user } = renderApp('/budgets/7');
  await user.click(within(await screen.findByRole('navigation', { name: 'Main' })).getByRole('button', { name: 'More' }));
  await user.click(await screen.findByRole('menuitem', { name: 'Budget settings' }));
  expect(within(await screen.findByRole('dialog', { name: 'Edit Casa 2027' })).getByRole('textbox', { name: 'Healthy range' })).toHaveValue('2%');
});

it('offers no settings to someone who does not own the budget', async () => {
  const { user } = renderApp('/budgets/7', { 'GET /budgets/7': { ...budget, role: 'Editor' } });
  await user.click(within(await screen.findByRole('navigation', { name: 'Main' })).getByRole('button', { name: 'More' }));
  await screen.findByRole('menuitem', { name: 'Members' });
  expect(screen.queryByRole('menuitem', { name: 'Budget settings' })).not.toBeInTheDocument();
});

it('creates a budget with its healthy range', async () => {
  const { user, writes } = renderApp('/', { 'POST /budgets': status(201, { ...budget, healthyRangePercent: 5 }) });
  await user.click(await screen.findByRole('button', { name: 'New budget' }));
  const form = await screen.findByRole('dialog', { name: 'New budget' });
  await user.type(within(form).getByRole('textbox', { name: 'Title' }), 'Casa 2028');
  const range = within(form).getByRole('textbox', { name: 'Healthy range' });
  expect(range).toHaveValue('2%');
  await user.clear(range);
  await user.type(range, '5');
  await user.click(within(form).getByRole('button', { name: 'Create' }));
  await waitFor(() => expect(writes()).toMatchObject([{ method: 'POST', path: '/budgets', body: { title: 'Casa 2028', healthyRangePercent: 5 } }]));
});
