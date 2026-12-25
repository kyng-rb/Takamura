import { keepPreviousData, queryOptions, useMutation, useQueryClient } from '@tanstack/react-query';
import { notifications } from '@mantine/notifications';
import type { YearMonth } from '../lib/month';
import { api, ApiError, read, type Schemas } from './client';
import type { operations } from './schema';

type Query<Name extends keyof operations> = NonNullable<operations[Name]['parameters']['query']>;

/** Every read, by screen. Keys start with what they depend on; any write refreshes them all (balances are computed from everything). */
export const queries = {
  me: () => queryOptions({ queryKey: ['me'], queryFn: ({ signal }) => read(api.GET('/api/me', { signal })) }),
  budgets: (includeArchived: boolean) =>
    queryOptions({ queryKey: ['budgets', includeArchived], queryFn: ({ signal }) => read(api.GET('/api/budgets', { params: { query: { includeArchived } }, signal })) }),
  budget: (budgetId: number) =>
    queryOptions({ queryKey: ['budget', budgetId], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}', { params: { path: { budgetId } }, signal })) }),
  tree: (budgetId: number) =>
    queryOptions({ queryKey: ['budget', budgetId, 'tree'], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/categories', { params: { path: { budgetId }, query: { includeArchived: true } }, signal })) }),
  month: (budgetId: number, month: YearMonth) =>
    queryOptions({ queryKey: ['budget', budgetId, 'month', month], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/months', { params: { path: { budgetId }, query: month }, signal })) }),
  balances: (budgetId: number, month: YearMonth) =>
    queryOptions({ queryKey: ['budget', budgetId, 'balances', month], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/balances', { params: { path: { budgetId }, query: month }, signal })) }),
  allocations: (budgetId: number, month: YearMonth) =>
    queryOptions({ queryKey: ['budget', budgetId, 'allocations', month], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/allocations', { params: { path: { budgetId }, query: month }, signal })) }),
  health: (budgetId: number, month: YearMonth) =>
    queryOptions({ queryKey: ['budget', budgetId, 'health', month], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/health', { params: { path: { budgetId }, query: month }, signal })) }),
  cash: (budgetId: number, month: YearMonth) =>
    queryOptions({ queryKey: ['budget', budgetId, 'cash', month], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/cash-balance', { params: { path: { budgetId }, query: month }, signal })) }),
  funds: (budgetId: number, month: YearMonth) =>
    queryOptions({ queryKey: ['budget', budgetId, 'funds', month], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/sinking-funds', { params: { path: { budgetId }, query: month }, signal })) }),
  bills: (budgetId: number, query: Query<'ListBills'>) =>
    queryOptions({
      queryKey: ['budget', budgetId, 'bills', query],
      queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/bills', { params: { path: { budgetId }, query }, signal })),
      placeholderData: keepPreviousData,
    }),
  bill: (billId: number) =>
    queryOptions({ queryKey: ['bill', billId], queryFn: ({ signal }) => read(api.GET('/api/bills/{billId}', { params: { path: { billId } }, signal })) }),
  /** The picture itself: it never changes, so it is read once. */
  billImage: (imageId: number) =>
    queryOptions({ queryKey: ['bill-image', imageId], staleTime: Infinity, queryFn: ({ signal }) => read(api.GET('/api/bill-images/{imageId}', { params: { path: { imageId } }, parseAs: 'blob', signal })) }),
  merchants: (budgetId: number) =>
    queryOptions({ queryKey: ['budget', budgetId, 'merchants'], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/merchants', { params: { path: { budgetId } }, signal })) }),
  poolEntries: (budgetId: number, query: Query<'ListPoolEntries'>) =>
    queryOptions({
      queryKey: ['budget', budgetId, 'pool', query],
      queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/pool-entries', { params: { path: { budgetId }, query }, signal })),
      placeholderData: keepPreviousData,
    }),
  spending: (budgetId: number, query: Query<'RetrieveMonthlySpending'>) =>
    queryOptions({
      queryKey: ['budget', budgetId, 'spending', query],
      queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/monthly-spending', { params: { path: { budgetId }, query }, signal })),
      placeholderData: keepPreviousData,
    }),
  yearToDate: (budgetId: number, { year, month }: YearMonth) =>
    queryOptions({ queryKey: ['budget', budgetId, 'ytd', year, month], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/year-to-date', { params: { path: { budgetId }, query: { year, throughMonth: month } }, signal })) }),
  schedules: (budgetId: number) =>
    queryOptions({ queryKey: ['budget', budgetId, 'schedules'], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/scheduled-bills', { params: { path: { budgetId } }, signal })) }),
  members: (budgetId: number) =>
    queryOptions({ queryKey: ['budget', budgetId, 'members'], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/members', { params: { path: { budgetId } }, signal })) }),
  invitations: (budgetId: number) =>
    queryOptions({ queryKey: ['budget', budgetId, 'invitations'], queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/invitations', { params: { path: { budgetId } }, signal })) }),
  history: (budgetId: number, query: Query<'RetrieveHistory'>) =>
    queryOptions({
      queryKey: ['budget', budgetId, 'history', query],
      queryFn: ({ signal }) => read(api.GET('/api/budgets/{budgetId}/history', { params: { path: { budgetId }, query }, signal })),
      placeholderData: keepPreviousData,
    }),
  rates: (query: Query<'ListExchangeRates'>) =>
    queryOptions({ queryKey: ['rates', query], queryFn: ({ signal }) => read(api.GET('/api/exchange-rates', { params: { query }, signal })), placeholderData: keepPreviousData }),
  /** The rate a bill of that day converts with, or null when there is none yet. */
  rateFor: (date: string) =>
    queryOptions({
      queryKey: ['rates', 'for', date],
      queryFn: ({ signal }) =>
        read(api.GET('/api/exchange-rates/{date}', { params: { path: { date } }, signal })).catch((error) => {
          if (error instanceof ApiError && error.status === 404) return null;
          throw error;
        }),
    }),
};

type WriteOptions<Output> = {
  /** Said once it is saved, like "Bill saved". */
  done?: string;
  onDone?: (output: Output) => void;
  /** Forms show their own errors; anything else is told in a notification. */
  quiet?: boolean;
};

const warningsOf = (output: unknown): string[] => (output as Partial<Schemas['AssignedMonth']> | undefined)?.warnings ?? [];

/** A change to the API: refreshes every read, then says it was saved with the API's warnings (C11). */
export function useWrite<Input, Output>(send: (input: Input) => Promise<Output>, { done, onDone, quiet }: WriteOptions<Output> = {}) {
  const client = useQueryClient();
  return useMutation<Output, Error, Input>({
    mutationFn: send,
    onSuccess: async (output) => {
      await client.invalidateQueries();
      onDone?.(output);
      if (done) notifications.show({ message: done, role: 'status' });
      for (const warning of warningsOf(output)) notifications.show({ title: 'Heads up', message: warning, role: 'status', autoClose: 9000 });
    },
    onError: async (error) => {
      if (error instanceof ApiError && error.isStale) await client.invalidateQueries();
      if (!quiet) notifications.show({ title: "That didn't work", message: error.message, role: 'alert', autoClose: 9000 });
    },
  });
}
