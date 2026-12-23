import { Button } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { CopyIcon, LockSimpleIcon, LockSimpleOpenIcon, WarningCircleIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoney } from '../../lib/money';
import { formatMonth, shiftMonth } from '../../lib/month';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { Envelope } from '../../ui/Envelope';
import { MonthSwitcher } from '../../ui/MonthSwitcher';
import { Empty, Loaded, Page, Stats } from '../../ui/Page';
import { CategoryIcon } from '../../ui/Picture';
import { AssignForm } from './AssignForm';
import { CoverForm } from './CoverForm';
import { EnvelopeForm } from './EnvelopeForm';
import { MonthBudgetForm } from './MonthBudgetForm';
import { MonthCheck } from './MonthCheck';

type Balance = Schemas['EnvelopeBalance'];
type Open = { form: 'assign' | 'budget' } | { form: 'cover' | 'envelope'; envelope: Balance };

const headline = (part: Schemas['MonthPart'] | undefined) =>
  !part ? 'Your month' : part.state === 'NotSet' ? 'No budget yet' : part.leftToAssign < 0 ? `${formatMoney(-part.leftToAssign)} over the budget` : `${formatMoney(part.leftToAssign)} left to assign`;

export function MonthPage() {
  const { budget, budgetId, month, canWrite } = useBudget();
  const overview = useQuery(queries.month(budgetId, month));
  const balances = useQuery(queries.balances(budgetId, month));
  const cash = useQuery(queries.cash(budgetId, month));
  const [open, setOpen] = useState<Open | null>(null);
  const close = () => setOpen(null);

  const part = overview.data?.month;
  const report = balances.data?.months[0];
  const all = report?.categories.flatMap((category) => category.subCategories) ?? [];
  // A closed month still moves money between envelopes, as long as its total stays the same (DEC-020).
  const canAssign = canWrite && part !== undefined && part.state !== 'NotSet';
  const filled = part && part.monthBudget > 0 ? Math.min(100, (part.allocated / part.monthBudget) * 100) : 0;

  return (
    <Page
      name={`${formatMonth(month)}, ${budget.title}`}
      title={headline(part)}
      above={<MonthSwitcher />}
      lead={
        <>
          {part && part.state !== 'NotSet' && (
            <>
              <p>{formatMoney(part.allocated)} of {formatMoney(part.monthBudget)} has a job{part.state === 'Closed' && '. This month is closed'}</p>
              <span className="level" aria-hidden style={{ height: 10, background: 'color-mix(in srgb, var(--on-header) 28%, transparent)' }}>
                <span style={{ width: `${filled}%`, background: 'var(--accent)' }} />
              </span>
            </>
          )}
          {canWrite && part && (
            <div className="row" style={{ marginTop: 6 }}>
              {canAssign && <Button onClick={() => setOpen({ form: 'assign' })}>{part.state === 'Closed' ? 'Move money' : 'Assign money'}</Button>}
              {part.state !== 'Closed' && (
                <Button variant={canAssign ? 'subtle' : 'filled'} onClick={() => setOpen({ form: 'budget' })}>{part.state === 'NotSet' ? 'Set month budget' : 'Change budget'}</Button>
              )}
            </div>
          )}
        </>
      }
      aside={
        overview.data && (
          <Stats
            items={[
              { label: 'In the pool', value: formatMoney(overview.data.pool.balance) },
              { label: 'Spent', value: report ? formatMoney(report.totals.spent) : '…' },
              { label: 'In the account', value: cash.data ? formatMoney(cash.data.total) : '…', note: cash.data?.missingRateBills ? `Without ${cash.data.missingRateBills} bills with no rate` : undefined },
            ]}
          />
        )
      }
    >
      {all.filter((envelope) => envelope.overspent).map((envelope) => (
        <div key={envelope.subCategoryId} className="notice" data-tone="danger">
          <span>
            <WarningCircleIcon size={24} weight="fill" className="danger" aria-hidden />
            {envelope.subCategory} is overspent by {formatMoney(-envelope.available)}
          </span>
          {canAssign && <Button variant="solid" onClick={() => setOpen({ form: 'cover', envelope })}>Cover it</Button>}
        </div>
      ))}

      <Loaded query={overview}>{() => null}</Loaded>
      <Loaded query={balances} height={340}>
        {() => <Envelopes categories={report?.categories ?? []} onOpen={(envelope) => setOpen({ form: 'envelope', envelope })} />}
      </Loaded>
      <MonthCheck />
      {part && canWrite && <MonthActions part={part} />}

      {open?.form === 'budget' && part && <MonthBudgetForm part={part} onClose={close} />}
      {open?.form === 'assign' && part && <AssignForm leftToAssign={part.leftToAssign} onClose={close} />}
      {open?.form === 'cover' && part && <CoverForm envelope={open.envelope} others={all.filter((other) => other !== open.envelope)} leftToAssign={part.leftToAssign} onClose={close} />}
      {open?.form === 'envelope' && <EnvelopeForm envelope={open.envelope} canAssign={canAssign} onClose={close} />}
    </Page>
  );
}

function detailOf({ type, assigned, spent, carriedIn }: Balance) {
  if (type !== 'Regular' && spent === 0) return `${formatMoney(assigned)} assigned this month`;
  return `${formatMoney(spent)} spent of ${formatMoney(carriedIn + assigned)}`;
}

function Envelopes({ categories, onOpen }: { categories: Schemas['CategoryBalances'][]; onOpen: (envelope: Balance) => void }) {
  const { budgetId, envelopes, tree } = useBudget();
  const shown = categories.filter((category) => category.subCategories.length > 0);
  if (shown.length === 0) {
    return (
      <Empty title="No envelopes yet">
        <p>Each subcategory is an envelope. Create your categories first, then give them money.</p>
        <p><Link to="/budgets/$budgetId/categories" params={{ budgetId: String(budgetId) }}>Create categories</Link></p>
      </Empty>
    );
  }
  return shown.map((category) => {
    const node = tree.find((one) => one.id === category.categoryId);
    return (
      <section key={category.categoryId} className="stack" aria-label={category.category}>
        <div className="row between">
          <h2 className="section-title row" style={{ gap: 8 }}><CategoryIcon icon={node?.icon} of="category" /> {category.category}</h2>
          <span className="muted">{formatMoney(category.subtotal.available)} available</span>
        </div>
        <div className="envelopes">
          {category.subCategories.map((envelope) => {
            const info = envelopes.get(envelope.subCategoryId);
            const had = envelope.carriedIn + envelope.assigned;
            return (
              <Envelope
                key={envelope.subCategoryId}
                name={envelope.subCategory}
                icon={info?.icon}
                position={info?.position ?? 0}
                amount={envelope.available}
                level={had > 0 ? (envelope.available / had) * 100 : 0}
                detail={detailOf(envelope)}
                badge={envelope.overspent ? <span className="badge" data-tone="danger">Overspent</span> : envelope.archived ? <span className="badge">Archived</span> : undefined}
                onOpen={() => onOpen(envelope)}
              />
            );
          })}
        </div>
      </section>
    );
  });
}

function MonthActions({ part }: { part: Schemas['MonthPart'] }) {
  const { budgetId, month } = useBudget();
  const before = shiftMonth(month, -1);
  const header = ifMatch(part.rowVersion);
  const path = { monthBudgetId: part.monthBudgetId ?? 0 };
  const closeMonth = useWrite(() => read(api.POST('/api/months/{monthBudgetId}/close', { params: { path, header } })), { done: `${formatMonth(month)} closed` });
  const reopen = useWrite(() => read(api.POST('/api/months/{monthBudgetId}/reopen', { params: { path, header } })), { done: `${formatMonth(month)} reopened` });
  const copy = useWrite(
    () => read(api.POST('/api/budgets/{budgetId}/copy-allocations', { params: { path: { budgetId } }, body: { fromYear: before.year, fromMonth: before.month, toYear: month.year, toMonth: month.month } })),
    { onDone: ({ created, skipped }) => notifications.show({ message: `${created.length} envelopes filled${skipped.length > 0 ? `, ${skipped.length} left as they were` : ''}` }) },
  );

  if (part.state === 'Closed') {
    return (
      <div className="row">
        <Button variant="default" leftSection={<LockSimpleOpenIcon size={18} aria-hidden />} loading={reopen.isPending} onClick={() => reopen.mutate(undefined)}>Reopen month</Button>
      </div>
    );
  }
  return (
    <div className="row">
      <ConfirmButton
        tone="solid"
        title={`Copy ${formatMonth(before)}?`}
        body={`Envelopes without money in ${formatMonth(month)} get what they had in ${formatMonth(before)}. Sinking funds get their suggested amount. Nothing already assigned changes.`}
        confirm="Copy"
        onConfirm={() => copy.mutate(undefined)}
        loading={copy.isPending}
        leftSection={<CopyIcon size={18} aria-hidden />}
      >
        Copy {formatMonth(before)}
      </ConfirmButton>
      {part.state === 'Open' && (
        <ConfirmButton
          tone="solid"
          title={`Close ${formatMonth(month)}?`}
          body={`${part.leftToAssign === 0 ? '' : `First assign the ${formatMoney(part.leftToAssign)} left: a month closes with its whole budget assigned. `}While it is closed its budget can't change, but money can still move between envelopes. You can reopen it.`}
          confirm="Close month"
          onConfirm={() => closeMonth.mutate(undefined)}
          loading={closeMonth.isPending}
          leftSection={<LockSimpleIcon size={18} aria-hidden />}
        >
          Close month
        </ConfirmButton>
      )}
    </div>
  );
}
