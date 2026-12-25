import { Button, SegmentedControl, TextInput } from '@mantine/core';
import { PlusIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { current } from '../../lib/current';
import { formatMoney } from '../../lib/money';
import { formatDate, formatMonth, monthKey, monthRange, today } from '../../lib/month';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { DateInput, MoneyInput, typedNumber, type Typed } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';
import { MonthSwitcher } from '../../ui/MonthSwitcher';
import { Empty, Loaded, Page, Stats } from '../../ui/Page';
import { Pager } from '../../ui/Pager';

type Entry = Schemas['PoolEntryItem'];

/** Starts over on another month, so the page and filter never outlive it. */
export function PoolPage() {
  return <Pool key={monthKey(useBudget().month)} />;
}

/** The money waiting to be budgeted, and what came in and out of it (UC-017, UC-018). */
function Pool() {
  const { budgetId, budget, month, canWrite } = useBudget();
  const [direction, setDirection] = useState('all');
  const [page, setPage] = useState(1);
  const [open, setOpen] = useState<'new' | Entry | null>(null);
  const overview = useQuery(queries.month(budgetId, month));
  const entries = useQuery(queries.poolEntries(budgetId, { ...monthRange(month), direction: direction === 'all' ? undefined : direction, page, pageSize: 50 }));
  const pool = overview.data?.pool;

  return (
    <Page
      name={`Pool, ${budget.title}`}
      title={pool ? `${formatMoney(pool.balance)} in the pool` : 'Pool'}
      above={<MonthSwitcher />}
      lead="Everything you receive lands here. Each month's budget is taken from it."
      aside={
        pool && (
          <Stats
            items={[
              { label: 'From before', value: formatMoney(pool.carriedIn) },
              { label: 'Came in', value: formatMoney(pool.in) },
              { label: 'Went out', value: formatMoney(pool.out) },
              { label: `Budget for ${formatMonth(month).split(' ')[0]}`, value: formatMoney(pool.monthBudget) },
            ]}
          />
        )
      }
    >
      <div className="row between">
        {canWrite && <Button leftSection={<PlusIcon weight="bold" aria-hidden />} onClick={() => setOpen('new')}>Add money</Button>}
        <SegmentedControl
          aria-label="Show"
          data={[{ value: 'all', label: 'All' }, { value: 'in', label: 'In' }, { value: 'out', label: 'Out' }]}
          value={direction}
          onChange={(value) => {
            setDirection(value);
            setPage(1);
          }}
        />
      </div>
      <Loaded query={entries}>
        {(list) => (list.items.length === 0 ? <Empty title={`Nothing ${direction === 'all' ? 'moved' : `went ${direction}`} in ${formatMonth(month)}`} /> : (
          <>
            <div className="table-box">
              <table className="table cards">
                <thead>
                  <tr><th scope="col">Description</th><th scope="col">Date</th><th scope="col">Recorded by</th><th scope="col" className="number">Amount</th></tr>
                </thead>
                <tbody>
                  {list.items.map((entry) => (
                    <tr key={entry.id}>
                      <th scope="row"><button type="button" className="link-button" aria-label={`Open ${entry.description}, ${formatDate(entry.date)}`} onClick={() => setOpen(entry)}>{entry.description}</button></th>
                      <td data-label="Date">{formatDate(entry.date)}</td>
                      <td data-label="Recorded by">{entry.createdBy?.displayName ?? 'Someone who left'}</td>
                      <td data-label="Amount" className="number"><strong>{entry.amount > 0 && '+'}{formatMoney(entry.amount)}</strong></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager {...list} onChange={setPage} />
          </>
        ))}
      </Loaded>
      {open && <EntryForm entry={open === 'new' ? undefined : current(entries.data?.items, open, (one) => one.id)} onClose={() => setOpen(null)} />}
    </Page>
  );
}

/** The API keeps one signed amount; people choose a direction and type a positive one. */
function EntryForm({ entry, onClose }: { entry?: Entry; onClose: () => void }) {
  const { budgetId, canWrite } = useBudget();
  const [direction, setDirection] = useState(entry && entry.amount < 0 ? 'out' : 'in');
  const [amount, setAmount] = useState<Typed>(entry ? Math.abs(entry.amount) : '');
  const [date, setDate] = useState(entry?.date ?? today());
  const [description, setDescription] = useState(entry?.description ?? '');
  const params = { path: { poolEntryId: entry?.id ?? 0 }, header: ifMatch(entry?.rowVersion) };
  const save = useWrite(
    () => {
      const typed = typedNumber(amount);
      const body = { date: date || null, description, amount: typed === null ? null : direction === 'out' ? -typed : typed };
      return entry ? read(api.PATCH('/api/pool-entries/{poolEntryId}', { params, body })) : read(api.POST('/api/budgets/{budgetId}/pool-entries', { params: { path: { budgetId } }, body }));
    },
    { done: 'Pool entry saved', onDone: onClose, quiet: true },
  );
  const remove = useWrite(() => read(api.DELETE('/api/pool-entries/{poolEntryId}', { params })), { done: 'Pool entry deleted', onDone: onClose, quiet: true });
  return (
    <FormModal
      opened size="md" title={entry ? 'Edit pool entry' : 'New pool entry'} submit="Save" busy={save.isPending || remove.isPending} error={save.error ?? remove.error} readOnly={!canWrite} onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
      extra={entry && <ConfirmButton title="Delete this entry?" body={`${entry.description}, ${formatMoney(entry.amount)}. This can't be undone.`} confirm="Delete entry" onConfirm={() => remove.mutate(undefined)}>Delete</ConfirmButton>}
    >
      <SegmentedControl aria-label="Direction" data={[{ value: 'in', label: 'Money in' }, { value: 'out', label: 'Money out' }]} value={direction} onChange={setDirection} />
      <div className="form-grid">
        <MoneyInput label="Amount" value={amount} onChange={setAmount} data-autofocus />
        <DateInput label="Date" value={date} max={today()} onChange={(event) => setDate(event.currentTarget.value)} />
      </div>
      <TextInput label="Description" value={description} onChange={(event) => setDescription(event.currentTarget.value)} />
    </FormModal>
  );
}
