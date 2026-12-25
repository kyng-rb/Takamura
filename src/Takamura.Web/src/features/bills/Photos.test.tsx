import { screen, waitFor, within } from '@testing-library/react';
import { beforeEach, expect, it, vi } from 'vitest';
import type { Schemas } from '../../api/client';
import { budget, problem, renderApp, status } from '../../test/render';

const at = '/budgets/7/bills?month=2027-02';
const item: Schemas['BillListItem'] = { id: 5, date: '2027-02-03', merchant: 'La Colonia', description: 'Compra', originalCurrency: 'USD', originalTotal: 100, total: 100, amount: 100, missingRate: false, lineCount: 1, createdBy: null, rowVersion: 'v5' };
const image = (id: number, position: number): Schemas['BillImageSummary'] => ({ id, position, contentType: 'image/jpeg', size: 9, rowVersion: `i${id}` });
const detail: Schemas['BillDetail'] = {
  id: 5, date: '2027-02-03', merchant: 'La Colonia', description: 'Compra', currency: 'USD', originalCurrency: 'USD', originalTotal: 100, total: 100, missingRate: false, createdBy: null, rowVersion: 'v5',
  lines: [{ position: 1, subCategoryId: 21, subCategory: 'Supermercado', categoryId: 2, category: 'Comida', description: null, quantity: null, amount: 100, originalAmount: 100 }], images: [], bySubCategory: [], byCategory: [],
};
const picture = () => new Response(new Blob(['picture']), { headers: { 'Content-Type': 'image/jpeg' } });
const answers = { 'GET /budgets/7/bills': { currency: 'USD', items: [item], page: 1, pageSize: 50, totalCount: 1, spent: 100 }, 'GET /bills/5': detail, 'PUT /bills/5': { ...detail, warnings: [] } };
const withImages = (...images: Schemas['BillImageSummary'][]) => ({ ...answers, 'GET /bills/5': { ...detail, images }, 'GET /bill-images/8': picture(), 'GET /bill-images/9': picture() });
const photo = (name: string) => new File(['big'], name, { type: 'image/png' });

// jsdom can't draw: what matters is the size of the canvas the picture is redrawn on.
let drawn: { width: number; height: number }[];
beforeEach(() => {
  drawn = [];
  vi.stubGlobal('createImageBitmap', async (file: File) => {
    if (file.name === 'broken.png') throw new DOMException('no', 'InvalidStateError');
    return { width: 4000, height: 3000, close() {} };
  });
  HTMLCanvasElement.prototype.getContext = (() => ({ fillRect() {}, drawImage() {} })) as never;
  HTMLCanvasElement.prototype.toBlob = function (done) {
    drawn.push({ width: this.width, height: this.height });
    done(new Blob(['small'], { type: 'image/jpeg' }));
  };
  URL.createObjectURL = () => 'blob:picture';
  URL.revokeObjectURL = () => {};
});

async function openBill(user: ReturnType<typeof renderApp>['user']) {
  await user.click(await screen.findByRole('button', { name: /Open bill from La Colonia/ }));
  const form = await screen.findByRole('dialog', { name: 'Edit bill' });
  return { form, photos: await within(form).findByRole('group', { name: 'Photos' }) };
}
const input = (photos: HTMLElement) => photos.querySelector<HTMLInputElement>('input[type=file]')!;

it('saves the bill first and then its photos, made smaller', async () => {
  const { user, writes } = renderApp(at, { ...answers, 'POST /budgets/7/bills': status(201, { ...detail, warnings: [] }), 'POST /bills/5/images': status(201, image(8, 1)) });
  await screen.findByRole('row', { name: /La Colonia/ });
  await user.click(screen.getAllByRole('button', { name: 'Add bill' })[0]!);
  const photos = within(await screen.findByRole('dialog', { name: 'New bill' })).getByRole('group', { name: 'Photos' });
  await user.upload(input(photos), [photo('front.png'), photo('back.png')]);
  expect(await within(photos).findByRole('button', { name: 'Remove back.png' })).toBeInTheDocument();
  expect(within(photos).queryByRole('button', { name: 'Add photos' })).not.toBeInTheDocument();
  await user.click(screen.getByRole('button', { name: 'Save bill' }));
  await waitFor(() => expect(writes().map((one) => `${one.method} ${one.path}`)).toEqual(['POST /budgets/7/bills', 'POST /bills/5/images', 'POST /bills/5/images']));
  expect(drawn).toEqual([{ width: 2000, height: 1500 }, { width: 2000, height: 1500 }]);
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
});

it('keeps a new bill whose photo failed, and tries again without recording it twice', async () => {
  let attempts = 0;
  const { user, writes } = renderApp(at, {
    ...answers,
    'POST /budgets/7/bills': status(201, { ...detail, warnings: [] }),
    'POST /bills/5/images': () => (attempts++ === 0 ? problem(500, 'Storage is away') : status(201, image(8, 1))),
  });
  await screen.findByRole('row', { name: /La Colonia/ });
  await user.click(screen.getAllByRole('button', { name: 'Add bill' })[0]!);
  const photos = within(await screen.findByRole('dialog', { name: 'New bill' })).getByRole('group', { name: 'Photos' });
  await user.upload(input(photos), photo('front.png'));
  await within(photos).findByRole('button', { name: 'Remove front.png' });
  await user.click(screen.getByRole('button', { name: 'Save bill' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('The bill is saved, but front.png is not: Storage is away');
  await user.click(screen.getByRole('button', { name: 'Save bill' }));
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  expect(writes().map((one) => `${one.method} ${one.path}`)).toEqual(['POST /budgets/7/bills', 'POST /bills/5/images', 'PUT /bills/5', 'POST /bills/5/images']);
});

it('shows the photos of a bill and removes one with its version when saving', async () => {
  const { user, writes } = renderApp(at, { ...withImages(image(8, 1), image(9, 2)), 'DELETE /bill-images/8': status(204) });
  const { photos } = await openBill(user);
  expect(await within(photos).findByRole('link', { name: 'Open photo 1' })).toHaveAttribute('href', 'blob:picture');
  expect(within(photos).queryByRole('button', { name: 'Add photos' })).not.toBeInTheDocument();
  await user.click(within(photos).getByRole('button', { name: 'Remove photo 1' }));
  expect(writes()).toEqual([]);
  expect(within(photos).getByRole('button', { name: 'Add photos' })).toBeInTheDocument();
  await user.click(screen.getByRole('button', { name: 'Save bill' }));
  await waitFor(() => expect(writes()).toHaveLength(2));
  expect(writes()[1]).toMatchObject({ method: 'DELETE', path: '/bill-images/8', ifMatch: '"i8"' });
});

it('says so when a picture cannot be read or there are too many', async () => {
  const { user } = renderApp(at, withImages(image(8, 1)));
  const { photos } = await openBill(user);
  await user.upload(input(photos), photo('broken.png'));
  expect(await within(photos).findByRole('alert')).toHaveTextContent("broken.png can't be read. Use a JPEG, PNG or WebP");
  await user.upload(input(photos), [photo('one.png'), photo('two.png')]);
  expect(await within(photos).findByRole('alert')).toHaveTextContent('A bill can have at most 2 photos');
  expect(within(photos).getByRole('button', { name: 'Remove one.png' })).toBeInTheDocument();
  expect(within(photos).queryByRole('button', { name: 'Remove two.png' })).not.toBeInTheDocument();
});

it('lets a viewer open the photos but not change them', async () => {
  const { user } = renderApp(at, { ...withImages(image(8, 1)), 'GET /budgets/7': { ...budget, role: 'Viewer' } });
  const { photos } = await openBill(user);
  expect(await within(photos).findByRole('link', { name: 'Open photo 1' })).toBeInTheDocument();
  expect(within(photos).queryByRole('button')).not.toBeInTheDocument();
});
