import { Button } from '@mantine/core';
import { PlusIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { current } from '../../lib/current';
import { formatMoney } from '../../lib/money';
import { formatDate } from '../../lib/month';
import { Empty, Loaded, Page } from '../../ui/Page';
import { repeatsOn } from './frequency';
import { ScheduleForm } from './ScheduleForm';

type Schedule = Schemas['ScheduledBillItem'];

/** A paused schedule is the one that needs someone, so it goes first. */
const pausedFirst = (list: Schedule[]) => [...list.filter((one) => one.state === 'Paused'), ...list.filter((one) => one.state !== 'Paused')];

/** Bills the app records on their day, once or as often as they repeat (UC-030). */
export function SchedulesPage() {
  const { budgetId, budget, canWrite } = useBudget();
  const schedules = useQuery(queries.schedules(budgetId));
  const [open, setOpen] = useState<{ schedule?: Schedule } | null>(null);

  return (
    <Page name={`Scheduled bills, ${budget.title}`} title="Scheduled bills" lead="Fixed bills like the mortgage or the phone, recorded for you on their day. Takamura only records them; it never pays.">
      {canWrite && <Button style={{ alignSelf: 'start' }} leftSection={<PlusIcon weight="bold" aria-hidden />} onClick={() => setOpen({})}>New scheduled bill</Button>}
      <Loaded query={schedules}>
        {(list) =>
          list.length === 0 ? (
            <Empty title="No scheduled bills yet"><p>Schedule a bill for one day, or as often as it repeats, and it records itself.</p></Empty>
          ) : (
            <Table items={pausedFirst(list)} canWrite={canWrite} onOpen={(schedule) => setOpen({ schedule })} />
          )
        }
      </Loaded>
      {open && <ScheduleForm key={open.schedule?.id ?? 'new'} schedule={open.schedule && current(schedules.data, open.schedule, (one) => one.id)} onClose={() => setOpen(null)} />}
    </Page>
  );
}

function Table({ items, canWrite, onOpen }: { items: Schedule[]; canWrite: boolean; onOpen: (schedule: Schedule) => void }) {
  return (
    <div className="table-box">
      <table className="table cards">
        <thead>
          <tr>
            <th scope="col">Merchant</th>
            <th scope="col">Repeats</th>
            <th scope="col">Envelopes</th>
            <th scope="col">Next</th>
            <th scope="col">State</th>
            <th scope="col" className="number">Amount</th>
          </tr>
        </thead>
        <tbody>
          {items.map((schedule) => (
            <tr key={schedule.id}>
              <th scope="row">
                <button type="button" className="link-button" aria-label={`${canWrite ? 'Edit' : 'See'} scheduled bill from ${schedule.merchant}`} onClick={() => onOpen(schedule)}>{schedule.merchant}</button>
                <p className="muted small">{schedule.description}</p>
              </th>
              <td data-label="Repeats">{repeatsOn(schedule)}</td>
              <td data-label="Envelopes">{[...new Set(schedule.lines.map((line) => line.subCategory))].join(', ')}</td>
              <td data-label="Next">{schedule.state === 'Ended' ? '' : formatDate(schedule.nextDate)}</td>
              <td data-label="State"><State schedule={schedule} canWrite={canWrite} /></td>
              <td data-label="Amount" className="number"><strong>{formatMoney(schedule.originalTotal, schedule.currency)}</strong></td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function State({ schedule, canWrite }: { schedule: Schedule; canWrite: boolean }) {
  // Any change clears the error and counts the next date again (UC-030): an empty one is how a schedule resumes.
  const resume = useWrite(() => read(api.PATCH('/api/scheduled-bills/{scheduledBillId}', { params: { path: { scheduledBillId: schedule.id }, header: ifMatch(schedule.rowVersion) }, body: {} })), { done: 'Schedule resumed' });
  if (schedule.state !== 'Paused') return <span className="badge">{schedule.state}</span>;
  return (
    <div className="stack" style={{ gap: 6, alignItems: 'flex-end' }}>
      <span className="badge" data-tone="danger">Paused</span>
      <p className="danger small">{schedule.lastError}</p>
      <p className="muted small">
        {schedule.frequency === 'Once'
          ? canWrite && 'Fix the cause first. Resuming records it on its date.'
          : <>{canWrite && 'Fix the cause first. Resuming goes on with the next date from today. '}Bills missed while it was paused are not recorded.</>}
      </p>
      {canWrite && <Button variant="solid" loading={resume.isPending} aria-label={`Resume ${schedule.merchant}`} onClick={() => resume.mutate(undefined)}>Resume</Button>}
    </div>
  );
}
