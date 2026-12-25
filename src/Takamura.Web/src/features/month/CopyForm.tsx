import { Select } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useState } from 'react';
import { api, read } from '../../api/client';
import { useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMonth, shiftMonth } from '../../lib/month';
import { FormModal } from '../../ui/FormModal';
import { MonthPicker } from '../../ui/MonthPicker';

const fundOptions = [{ value: 'Suggested', label: 'What they need by their due date' }, { value: 'Copy', label: 'The amount they had' }];

/** Fills the month's envelopes with what they had in an earlier one (UC-023). */
export function CopyForm({ onClose }: { onClose: () => void }) {
  const { budgetId, month } = useBudget();
  const [from, setFrom] = useState(shiftMonth(month, -1));
  const [sinkingFunds, setSinkingFunds] = useState('Suggested');
  const copy = useWrite(
    () => read(api.POST('/api/budgets/{budgetId}/copy-allocations', { params: { path: { budgetId } }, body: { fromYear: from.year, fromMonth: from.month, toYear: month.year, toMonth: month.month, sinkingFunds } })),
    {
      quiet: true,
      onDone: ({ created, skipped }) => {
        notifications.show({ message: `${created.length} envelopes filled${skipped.length > 0 ? `, ${skipped.length} left as they were` : ''}` });
        onClose();
      },
    },
  );
  return (
    <FormModal
      opened size="md" title={`Copy into ${formatMonth(month)}`} submit="Copy" busy={copy.isPending} error={copy.error} onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        copy.mutate(undefined);
      }}
    >
      <p>Envelopes without money in {formatMonth(month)} get what they had in the month you choose. Nothing already assigned changes.</p>
      <div className="stack" style={{ gap: 6, alignItems: 'flex-start' }}><span aria-hidden>Copy from</span><MonthPicker label="Copy from" value={from} onChange={setFrom} /></div>
      <Select label="Sinking funds" data={fundOptions} allowDeselect={false} value={sinkingFunds} onChange={(value) => setSinkingFunds(value!)} />
    </FormModal>
  );
}
