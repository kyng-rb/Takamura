import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoney } from '../../lib/money';
import { formatMonth } from '../../lib/month';
import { MoneyInput, typedNumber, type Typed } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';

/** How much of the pool this month may assign (UC-042). */
export function MonthBudgetForm({ part, onClose }: { part: Schemas['MonthPart']; onClose: () => void }) {
  const { budgetId, month } = useBudget();
  const [amount, setAmount] = useState<Typed>(part.monthBudgetId === null ? '' : part.monthBudget);
  const save = useWrite(
    (value: number | null) => read(api.PUT('/api/budgets/{budgetId}/months', { params: { path: { budgetId }, header: ifMatch(part.rowVersion) }, body: { ...month, amount: value } })),
    { done: 'Month budget saved', onDone: onClose, quiet: true },
  );
  return (
    <FormModal
      opened
      size="md"
      title={`Budget for ${formatMonth(month)}`}
      submit="Save"
      busy={save.isPending}
      error={save.error}
      onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(typedNumber(amount));
      }}
    >
      <MoneyInput label="Month budget" description={`Taken from the pool, which can still give ${formatMoney(part.canRaiseBy)}.`} value={amount} onChange={setAmount} data-autofocus />
    </FormModal>
  );
}
