import { screen, waitFor, within } from '@testing-library/react';
import { expect, it } from 'vitest';
import { problem, renderApp, status } from '../../test/render';

const at = '/budgets/7/categories';

it('creates a category with an icon and its first subcategories', async () => {
  const { user, writes } = renderApp(at, { 'POST /budgets/7/categories': status(201, {}) });
  await user.click(await screen.findByRole('button', { name: 'New category' }));
  const form = await screen.findByRole('dialog', { name: 'New category' });
  await user.type(within(form).getByRole('textbox', { name: 'Name' }), 'Transporte');
  await user.click(within(form).getByRole('button', { name: 'Icon: none' }));
  await user.type(await screen.findByRole('textbox', { name: 'Search icons' }), 'gas');
  await user.click(await screen.findByRole('button', { name: 'gas pump' }));
  await user.type(within(form).getByRole('textbox', { name: 'Subcategory 1' }), 'Gasolina');
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes()).toHaveLength(1));
  expect(writes()[0]!.body).toEqual({ description: 'Transporte', icon: 'gas-pump', subCategories: [{ description: 'Gasolina', type: 'Regular', icon: null }] });
});

it('removes an icon by sending it blank', async () => {
  const { user, writes } = renderApp(at, { 'PATCH /subcategories/12': {} });
  await user.click(await screen.findByRole('button', { name: 'Edit Luz' }));
  const form = await screen.findByRole('dialog', { name: 'Edit Luz' });
  await user.click(within(form).getByRole('button', { name: 'Icon: lightning' }));
  await user.click(await screen.findByRole('button', { name: 'Remove icon' }));
  await user.click(within(form).getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(writes()[0]).toMatchObject({ method: 'PATCH', path: '/subcategories/12', ifMatch: '"s12"', body: { description: 'Luz', icon: '', type: 'Regular' } }));
});

it('moves a subcategory up', async () => {
  const { user, writes } = renderApp(at, { 'PATCH /subcategories/12': {} });
  await user.click(await screen.findByRole('button', { name: 'Move Luz up' }));
  await waitFor(() => expect(writes()[0]).toMatchObject({ path: '/subcategories/12', body: { sortOrder: 1 } }));
});

it('says why a category in use cannot be deleted', async () => {
  const { user } = renderApp(at, { 'DELETE /subcategories/12': problem(400, 'Subcategory has bills, archive it instead') });
  await user.click(await screen.findByRole('button', { name: 'Edit Luz' }));
  await user.click(await screen.findByRole('button', { name: 'Delete' }));
  await user.click(await screen.findByRole('button', { name: 'Delete subcategory' }));
  expect(await screen.findByText('Subcategory has bills, archive it instead')).toBeInTheDocument();
});
