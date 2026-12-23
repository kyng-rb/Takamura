import { useQuery } from '@tanstack/react-query';
import { api, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';

export type Assignment = { subCategoryId: number; amount: number | null; description?: string | null };

/** What the month's envelopes were given, and one change that sets several at once (UC-019). */
export function useAllocations(options: { done: string; onDone: () => void }) {
  const { budgetId, month } = useBudget();
  const query = useQuery(queries.allocations(budgetId, month));
  const rows = new Map(query.data?.allocations.map((row): [number, Schemas['AllocationRow']] => [row.subCategoryId, row]));

  const save = useWrite(
    (changes: Assignment[]) =>
      read(
        api.PUT('/api/budgets/{budgetId}/allocations', {
          params: { path: { budgetId } },
          body: {
            ...month,
            // A note and a version not mentioned are the ones the envelope already had.
            allocations: changes.map(({ subCategoryId, amount, description }) => ({
              subCategoryId, amount,
              description: description === undefined ? (rows.get(subCategoryId)?.description ?? null) : description,
              rowVersion: rows.get(subCategoryId)?.rowVersion ?? null,
            })),
          },
        }),
      ),
    { ...options, quiet: true },
  );
  return { query, save, assigned: (subCategoryId: number) => rows.get(subCategoryId)?.amount ?? 0, note: (subCategoryId: number) => rows.get(subCategoryId)?.description ?? '' };
}
