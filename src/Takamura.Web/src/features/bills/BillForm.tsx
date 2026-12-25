import { Autocomplete, SegmentedControl, TextInput } from '@mantine/core';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoney, type Currency } from '../../lib/money';
import { formatDate, today } from '../../lib/month';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { DateInput } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';
import { Loaded } from '../../ui/Page';
import { BillLines, emptyLine, toDrafts, toLineInputs, totalOf } from './BillLines';
import { noChanges, Photos, savePhotos } from './Photos';

export const currencies = [{ value: 'USD', label: 'Dollars' }, { value: 'NIO', label: 'Córdobas' }];

/** Records a bill, or corrects one already recorded (UC-025, UC-026). */
export function BillForm({ billId, onClose }: { billId?: number; onClose: () => void }) {
  const bill = useQuery({ ...queries.bill(billId ?? 0), enabled: billId !== undefined });
  if (billId === undefined) return <Form onClose={onClose} />;
  if (bill.data) return <Form bill={bill.data} onClose={onClose} />;
  return (
    <FormModal opened title="Edit bill" submit="Save bill" busy={false} error={null} readOnly onClose={onClose} onSubmit={(event) => event.preventDefault()}>
      <Loaded query={bill}>{() => null}</Loaded>
    </FormModal>
  );
}

function Form({ bill: opened, onClose }: { bill?: Schemas['BillDetail']; onClose: () => void }) {
  const { budgetId, canWrite } = useBudget();
  const client = useQueryClient();
  // A new bill gets its id when it is saved, even if a photo then fails: saving again must correct it, not record it twice.
  const [id, setId] = useState(opened?.id);
  const bill = useQuery({ ...queries.bill(id ?? 0), enabled: id !== undefined }).data;
  const [photos, setPhotos] = useState(noChanges);
  const [draft, setDraft] = useState(() => ({
    date: bill?.date ?? today(), merchant: bill?.merchant ?? '', description: bill?.description ?? '',
    currency: (bill?.originalCurrency ?? 'USD') as Currency, lines: bill ? toDrafts(bill.lines) : [emptyLine(1)],
  }));
  const change = (part: Partial<typeof draft>) => setDraft((before) => ({ ...before, ...part }));
  const merchants = useQuery(queries.merchants(budgetId));

  const save = useWrite(
    async () => {
      const body = { ...draft, date: draft.date || null, lines: toLineInputs(draft.lines) };
      const before = bill ?? (id === undefined ? undefined : await client.fetchQuery(queries.bill(id)));
      const saved = before
        ? await read(api.PUT('/api/bills/{billId}', { params: { path: { billId: before.id }, header: ifMatch(before.rowVersion) }, body }))
        : await read(api.POST('/api/budgets/{budgetId}/bills', { params: { path: { budgetId } }, body }));
      setId(saved.id);
      const { left, error } = await savePhotos(saved.id, before?.images ?? [], photos);
      if (error) {
        setPhotos(left);
        await client.invalidateQueries();
        throw error;
      }
      return saved;
    },
    { done: 'Bill saved', onDone: onClose, quiet: true },
  );
  const remove = useWrite(
    () => read(api.DELETE('/api/bills/{billId}', { params: { path: { billId: bill!.id }, header: ifMatch(bill!.rowVersion) } })),
    { done: 'Bill deleted', onDone: onClose, quiet: true },
  );

  return (
    <FormModal
      opened
      title={bill ? 'Edit bill' : 'New bill'}
      submit="Save bill"
      busy={save.isPending || remove.isPending}
      error={save.error ?? remove.error}
      readOnly={!canWrite}
      onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
      extra={
        bill && (
          <ConfirmButton title="Delete this bill?" body={`${bill.merchant}, ${formatDate(bill.date)}. Its money goes back to its envelopes.`} confirm="Delete bill" onConfirm={() => remove.mutate(undefined)}>
            Delete
          </ConfirmButton>
        )
      }
    >
      <div className="form-grid">
        <Autocomplete label="Merchant" openOnFocus={false} value={draft.merchant} onChange={(merchant) => change({ merchant })} data={merchants.data?.items.map((item) => item.merchant) ?? []} limit={6} data-autofocus />
        <DateInput label="Date" value={draft.date} max={today()} onChange={(event) => change({ date: event.currentTarget.value })} />
      </div>
      <TextInput label="Description" value={draft.description} onChange={(event) => change({ description: event.currentTarget.value })} />
      <SegmentedControl aria-label="Currency" data={currencies} value={draft.currency} onChange={(currency) => change({ currency: currency as Currency })} style={{ alignSelf: 'start' }} />
      <BillLines lines={draft.lines} onChange={(lines) => change({ lines })} currency={draft.currency} />
      <Photos images={bill?.images ?? []} changes={photos} onChange={setPhotos} canWrite={canWrite} />
      {draft.currency === 'NIO' && draft.date && <InDollars date={draft.date} total={totalOf(draft.lines)} />}
    </FormModal>
  );
}

/** What a bill in córdobas is worth, with the rate the API will use (DEC-022). */
function InDollars({ date, total }: { date: string; total: number }) {
  const rate = useQuery(queries.rateFor(date));
  if (rate.data === undefined) return null;
  if (rate.data === null) return <p className="notice" data-tone="danger">There is no exchange rate for this date yet.</p>;
  return (
    <p className="muted">
      About {formatMoney(total / rate.data.rate)} at {rate.data.rate} from {formatDate(rate.data.rateDate)}
      {rate.data.stale && '. That rate is old'}
    </p>
  );
}
