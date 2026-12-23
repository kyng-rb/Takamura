import { Switch } from '@mantine/core';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoney } from '../../lib/money';
import { formatMonth, type YearMonth } from '../../lib/month';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { MoneyInput, typedNumber, type Typed } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';
import { MonthPicker } from '../../ui/MonthPicker';
import { targetOf } from './target';

/** A fund's target: how much, by when and whether it comes back every year. Closing its cycle is a separate step (UC-037). */
export function FundForm({ fund, onClose }: { fund: Schemas['SinkingFundMonth']; onClose: () => void }) {
  const { month, canWrite } = useBudget();
  const target = targetOf(fund);
  const [amount, setAmount] = useState<Typed>(target?.amount ?? '');
  const [start, setStart] = useState<YearMonth>(target?.start ?? month);
  const [due, setDue] = useState<YearMonth>(target?.due ?? month);
  const [yearly, setYearly] = useState(target ? target.recurrence === 'Yearly' : true);
  const params = { path: { subCategoryId: fund.subCategoryId }, header: ifMatch(fund.rowVersion) };

  const save = useWrite(
    () =>
      read(
        api.PUT('/api/sinking-funds/{subCategoryId}', {
          params,
          body: { targetAmount: typedNumber(amount), startYear: start.year, startMonth: start.month, dueYear: due.year, dueMonth: due.month, recurrence: yearly ? 'Yearly' : 'None' },
        }),
      ),
    { done: 'Target saved', onDone: onClose, quiet: true },
  );
  const remove = useWrite(() => read(api.DELETE('/api/sinking-funds/{subCategoryId}', { params })), { done: 'Target removed', onDone: onClose, quiet: true });
  const closeCycle = useWrite(
    () => read(api.POST('/api/sinking-funds/{subCategoryId}/close-cycle', { params, body: { paidYear: month.year, paidMonth: month.month } })),
    { done: 'Cycle closed', onDone: onClose, quiet: true },
  );
  const writes = [save, remove, closeCycle];

  return (
    <FormModal
      opened title={`Target for ${fund.subCategory}`} submit="Save" busy={writes.some((write) => write.isPending)} error={writes.find((write) => write.error)?.error ?? null} readOnly={!canWrite} onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
      extra={
        target && (
          <>
            <ConfirmButton title="Remove this target?" body={`${fund.subCategory} keeps its money, but stops suggesting how much to save.`} confirm="Remove target" onConfirm={() => remove.mutate(undefined)}>Remove</ConfirmButton>
            <ConfirmButton
              tone="solid" title={`Was it paid in ${formatMonth(month)}?`} confirm="Close cycle" onConfirm={() => closeCycle.mutate(undefined)}
              body={`This closes the cycle due in ${formatMonth(target.due)}. ${target.recurrence === 'Yearly' ? 'The next one starts the month after, due 12 months later.' : "It doesn't repeat, so no other one starts."} Record its bill first if you haven't.`}
            >
              It was paid
            </ConfirmButton>
          </>
        )
      }
    >
      <MoneyInput label="Target amount" description={target && `${formatMoney(fund.available)} saved so far.`} value={amount} onChange={setAmount} data-autofocus />
      <div className="form-grid">
        <div className="stack" style={{ gap: 6 }}><span aria-hidden>Start saving in</span><MonthPicker label="Start month" value={start} onChange={setStart} /></div>
        <div className="stack" style={{ gap: 6 }}><span aria-hidden>Due in</span><MonthPicker label="Due month" value={due} onChange={setDue} /></div>
      </div>
      <Switch label="It comes back every year" checked={yearly} onChange={(event) => setYearly(event.currentTarget.checked)} />
    </FormModal>
  );
}
