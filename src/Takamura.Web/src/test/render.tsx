import { createMemoryHistory } from '@tanstack/react-router';
import { render } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { vi } from 'vitest';
import { App } from '../app/App';
import { signIn } from '../auth/session';
import type { Schemas } from '../api/client';

export type Sent = { method: string; path: string; query: Record<string, string>; ifMatch: string | null; body: unknown };
type Answer = unknown | ((sent: Sent) => unknown);

/** An answer that isn't a plain 200. */
export const status = (code: number, body?: unknown) => new Response(body === undefined ? null : JSON.stringify(body), { status: code, headers: { 'Content-Type': 'application/json' } });
export const problem = (code: number, ...errors: string[]) => status(code, { status: code, detail: errors[0], errors });

const category = (id: number, description: string, icon: string | null, subCategories: Schemas['SubCategoryNode'][]): Schemas['CategoryNode'] => ({ id, description, icon, sortOrder: id, archived: false, rowVersion: `c${id}`, subCategories });
const sub = (id: number, description: string, icon: string | null = null, type: Schemas['SubCategoryType'] = 'Regular'): Schemas['SubCategoryNode'] => ({ id, description, icon, type, sortOrder: id, archived: false, rowVersion: `s${id}` });

export const tree = [
  category(1, 'Vivienda', 'house', [sub(11, 'Hipoteca', 'bank'), sub(12, 'Luz', 'lightning')]),
  category(2, 'Comida', null, [sub(21, 'Supermercado', 'shopping-cart')]),
  category(3, 'Metas', 'target', [sub(31, 'Ahorro', 'piggy-bank', 'Saving'), sub(32, 'Matrícula', null, 'SinkingFund')]),
];

export const budget: Schemas['BudgetSummary'] = { id: 7, title: 'Casa 2027', role: 'Owner', ownerDisplayName: 'Ana', archived: false, healthyRangePercent: 2, rowVersion: 'b7' };

const envelope = (node: Schemas['SubCategoryNode'], carriedIn: number, assigned: number, spent: number): Schemas['EnvelopeBalance'] => {
  const available = carriedIn + assigned - spent;
  return { subCategoryId: node.id, subCategory: node.description, type: node.type, archived: false, carriedIn, assigned, spent, available, overspent: available < 0, overspentSince: available < 0 ? '2027-02' : null };
};
const amounts: Record<number, [number, number, number]> = { 11: [0, 900, 900], 12: [5, 60, 80], 21: [0, 400, 150], 31: [100, 50, 0], 32: [200, 100, 0] };
const totals = { assigned: 1510, spent: 1130, available: 685 };
export const balances: Schemas['BalanceReport'] = {
  currency: 'USD',
  months: [{ year: 2027, month: 2, byType: [], totals, categories: tree.map((node) => ({ categoryId: node.id, category: node.description, subtotal: totals, subCategories: node.subCategories.map((item) => envelope(item, ...amounts[item.id]!)) })) }],
};

export const month: Schemas['MonthOverview'] = {
  currency: 'USD',
  pool: { carriedIn: 500, in: 2000, out: 0, monthBudget: 1600, balance: 900 },
  month: { year: 2027, month: 2, monthBudgetId: 70, monthBudget: 1600, allocated: 1510, leftToAssign: 90, state: 'Open', closedAt: null, canRaiseBy: 900, rowVersion: 'm70' },
};

const allocations: Schemas['AllocationList'] = {
  currency: 'USD', allocated: 1510, monthBudget: 1600, leftToAssign: 90,
  allocations: tree.flatMap((node) => node.subCategories.map((item) => ({
    id: item.id * 10, description: null, amount: amounts[item.id]![1], month: 2, year: 2027, type: item.type === 'Regular' ? 'Outcome' as const : 'Saving' as const,
    subCategoryId: item.id, subCategory: item.description, subCategoryType: item.type, categoryId: node.id, category: node.description, rowVersion: `a${item.id}`,
  }))),
};

const defaults: Record<string, Answer> = {
  'GET /me': { id: 1, email: 'ana@example.com', displayName: 'Ana', rowVersion: 'u1' },
  'GET /budgets': [budget],
  'GET /budgets/7': budget,
  'GET /budgets/7/categories': tree,
  'GET /budgets/7/balances': balances,
  'GET /budgets/7/months': month,
  'GET /budgets/7/allocations': allocations,
  'GET /budgets/7/health': { month: '2027-02', ok: false, checks: [{ code: 'NoOverspending', ok: false, detail: '1 envelope is overspent', items: [{ id: 12, name: 'Luz', amount: -15 }] }, { code: 'NoStaleRates', ok: true, detail: 'Every bill in córdobas has a recent rate', items: [] }] },
  'GET /budgets/7/cash-balance': { year: 2027, month: 2, currency: 'USD', pool: 900, unassigned: 90, regular: 235, saving: 150, sinkingFunds: 300, total: 1675, bySubCategory: [], missingRateBills: 0 },
  'GET /budgets/7/merchants': { items: [{ merchant: 'La Colonia', billCount: 3, lastUsed: '2027-02-01' }] },
};

/** The whole app at an address, against an API that answers with these. Every request it sends is kept. */
export function renderApp(address: string, answers: Record<string, Answer> = {}) {
  const sent: Sent[] = [];
  const known = { ...defaults, ...answers };
  vi.stubGlobal('fetch', async (request: Request) => {
    const url = new URL(request.url);
    const path = url.pathname.replace('/api', '');
    const body = request.method === 'GET' ? undefined : await request.json().catch(() => undefined);
    const one: Sent = { method: request.method, path, query: Object.fromEntries(url.searchParams), ifMatch: request.headers.get('If-Match'), body };
    sent.push(one);
    const found = known[`${request.method} ${path}`];
    const answer = typeof found === 'function' ? found(one) : found;
    if (answer instanceof Response) return answer.clone();
    return answer === undefined ? problem(404, `The test has no answer for ${request.method} ${path}`) : status(200, answer);
  });
  signIn('a-token');
  render(<App history={createMemoryHistory({ initialEntries: [address] })} />);
  return { user: userEvent.setup(), sent, writes: () => sent.filter((one) => one.method !== 'GET') };
}
