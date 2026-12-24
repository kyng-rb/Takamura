import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import { budget, renderApp } from '../../test/render';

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
