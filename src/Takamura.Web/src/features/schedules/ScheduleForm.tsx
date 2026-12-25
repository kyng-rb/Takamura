import { Autocomplete, SegmentedControl, Select, TextInput } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import type { Currency } from '../../lib/money';
import { today } from '../../lib/month';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { DateInput } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';
import { currencies } from '../bills/BillForm';
import { BillLines, emptyLine, toDrafts, toLineInputs } from '../bills/BillLines';
import { frequencies } from './frequency';

type Frequency = Schemas['ScheduleFrequency'];
type Schedule = Schemas['ScheduledBillItem'];

/** 1 to 28, and 0 for the last day (UC-030). */
const days = [...Array.from({ length: 28 }, (_, index) => ({ value: String(index + 1), label: String(index + 1) })), { value: '0', label: 'Last day' }];

/** Defines a scheduled bill, or changes one (UC-030). */
export function ScheduleForm({ schedule, onClose }: { schedule?: Schedule; onClose: () => void }) {
  const { budgetId, canWrite } = useBudget();
  const merchants = useQuery(queries.merchants(budgetId));
  const [draft, setDraft] = useState(() => ({
    merchant: schedule?.merchant ?? '', description: schedule?.description ?? '', currency: (schedule?.currency ?? 'USD') as Currency,
    lines: schedule ? toDrafts(schedule.lines.map((line) => ({ ...line, originalAmount: line.amount }))) : [emptyLine(1)],
    frequency: (schedule?.frequency ?? 'Monthly') as Frequency, day: String(schedule?.dayOfMonth ?? 1), startDate: schedule?.startDate ?? today(), endDate: schedule?.endDate ?? '',
  }));
  const change = (part: Partial<typeof draft>) => setDraft((before) => ({ ...before, ...part }));

  const once = draft.frequency === 'Once';
  const monthly = draft.frequency === 'Monthly';

  const save = useWrite(
    () => {
      const { day, lines, endDate, startDate, ...rest } = draft;
      // An empty end date is sent as null; for a change the API keeps the one it has (see the hint below).
      const body = { ...rest, lines: toLineInputs(lines), dayOfMonth: monthly ? Number(day) : null, startDate: startDate || null, endDate: once ? null : endDate || null };
      return schedule
        ? read(api.PATCH('/api/scheduled-bills/{scheduledBillId}', { params: { path: { scheduledBillId: schedule.id }, header: ifMatch(schedule.rowVersion) }, body }))
        : read(api.POST('/api/budgets/{budgetId}/scheduled-bills', { params: { path: { budgetId } }, body }));
    },
    { done: 'Schedule saved', onDone: onClose, quiet: true },
  );
  const remove = useWrite(
    () => read(api.DELETE('/api/scheduled-bills/{scheduledBillId}', { params: { path: { scheduledBillId: schedule!.id }, header: ifMatch(schedule!.rowVersion) } })),
    { done: 'Schedule deleted', onDone: onClose, quiet: true },
  );

  return (
    <FormModal
      opened
      title={schedule ? 'Edit scheduled bill' : 'New scheduled bill'}
      submit="Save schedule"
      busy={save.isPending || remove.isPending}
      error={save.error ?? remove.error}
      readOnly={!canWrite}
      onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
      extra={
        schedule && (
          <ConfirmButton title="Delete this schedule?" body={`${schedule.merchant} will not be recorded again. Bills it already recorded stay.`} confirm="Delete schedule" onConfirm={() => remove.mutate(undefined)}>
            Delete
          </ConfirmButton>
        )
      }
    >
      {schedule?.state === 'Paused' && <p className="muted">Saving also resumes this schedule{once ? ', and its bill is recorded on its date' : ', from its next date on'}.</p>}
      <div className="form-grid">
        <Autocomplete label="Merchant" openOnFocus={false} value={draft.merchant} onChange={(merchant) => change({ merchant })} data={merchants.data?.items.map((item) => item.merchant) ?? []} limit={6} data-autofocus />
        <TextInput label="Description" value={draft.description} onChange={(event) => change({ description: event.currentTarget.value })} />
      </div>
      <SegmentedControl aria-label="Currency" data={currencies} value={draft.currency} onChange={(currency) => change({ currency: currency as Currency })} style={{ alignSelf: 'start' }} />
      <BillLines lines={draft.lines} onChange={(lines) => change({ lines })} currency={draft.currency} />
      <div className="form-grid">
        <Select label="Repeats" data={frequencies} value={draft.frequency} allowDeselect={false} onChange={(frequency) => change({ frequency: (frequency as Frequency | null) ?? draft.frequency })} />
        {monthly && <Select label="Day of month" data={days} value={draft.day} allowDeselect={false} onChange={(day) => change({ day: day ?? draft.day })} />}
        <DateInput label={once ? 'Date' : monthly ? 'Start date' : 'First date'} value={draft.startDate} onChange={(event) => change({ startDate: event.currentTarget.value })} />
        {!once && (
          <DateInput
            label="End date (optional)" value={draft.endDate} onChange={(event) => change({ endDate: event.currentTarget.value })}
            description={schedule?.endDate ? 'An end date can be moved, but not removed.' : undefined}
          />
        )}
      </div>
    </FormModal>
  );
}
