import { Button } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { getRouteApi, Link, Outlet, useNavigate } from '@tanstack/react-router';
import { useMemo, useState } from 'react';
import { queries } from '../api/queries';
import { BillForm } from '../features/bills/BillForm';
import { EditBudgetForm } from '../features/budgets/EditBudgetForm';
import { currentMonth, parseMonth } from '../lib/month';
import { Failed, Loaded } from '../ui/Page';
import { BudgetContext, indexEnvelopes, type BudgetView } from './budget-context';
import { Shell } from './Shell';

const route = getRouteApi('/budgets/$budgetId');

/** Everything inside a budget: reads it and its categories once, and keeps the bill form at hand on every screen. */
export function BudgetLayout() {
  const budgetId = Number(route.useParams().budgetId);
  const search = route.useSearch();
  const month = useMemo(() => parseMonth(search.month) ?? currentMonth(), [search.month]);
  const budget = useQuery(queries.budget(budgetId));
  const tree = useQuery(queries.tree(budgetId));
  const [settings, setSettings] = useState(false);
  const navigate = useNavigate();
  const [bill, setBill] = useState<{ id?: number } | null>(null);

  const view = useMemo<BudgetView | null>(
    () =>
      budget.data && tree.data
        ? {
            budgetId, budget: budget.data, month, tree: tree.data, envelopes: indexEnvelopes(tree.data),
            canWrite: budget.data.role !== 'Viewer' && !budget.data.archived,
            isOwner: budget.data.role === 'Owner',
            openBill: (id) => setBill({ id }),
            openSettings: () => setSettings(true),
          }
        : null,
    [budgetId, budget.data, month, tree.data],
  );

  if (!view) {
    const failed = [budget, tree].find((query) => query.isError);
    return (
      <Shell view={null}>
        <main id="content" className="page">
          {failed ? (
            <>
              <Failed error={failed.error!} retry={() => void failed.refetch()} />
              <Button variant="default" style={{ alignSelf: 'start' }} renderRoot={(props) => <Link to="/" {...props} />}>All budgets</Button>
            </>
          ) : (
            <Loaded query={budget} height={320}>{() => null}</Loaded>
          )}
        </main>
      </Shell>
    );
  }

  return (
    <BudgetContext value={view}>
      <Shell view={view}>
        <Outlet />
      </Shell>
      {bill && <BillForm key={bill.id ?? 'new'} billId={bill.id} onClose={() => setBill(null)} />}
      {settings && <EditBudgetForm budget={view.budget} onClose={() => setSettings(false)} onDeleted={() => void navigate({ to: '/' })} />}
    </BudgetContext>
  );
}
