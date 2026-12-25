import { useQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { useState } from 'react';
import type { Schemas } from '../../api/client';
import { queries } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { current } from '../../lib/current';
import { formatMoney } from '../../lib/money';
import { formatMonth } from '../../lib/month';
import { Envelope } from '../../ui/Envelope';
import { MonthSwitcher } from '../../ui/MonthSwitcher';
import { Empty, Loaded, Page, Stats } from '../../ui/Page';
import { FundForm } from './FundForm';
import { PaidFund } from './PaidFund';
import { targetOf } from './target';

type Fund = Schemas['SinkingFundMonth'];

const statuses: Record<Schemas['FundStatus'], { name: string; tone?: 'danger' | 'solid' }> = {
  NoTarget: { name: 'No target' },
  NotStarted: { name: 'Not started' },
  Overdue: { name: 'Overdue', tone: 'danger' },
  Funded: { name: 'Funded', tone: 'solid' },
  OnTrack: { name: 'On track' },
  Behind: { name: 'Behind', tone: 'danger' },
};

function describe(fund: Fund) {
  const target = targetOf(fund);
  if (!target) return 'Set how much it needs and when';
  return (
    <>
      of {formatMoney(target.amount)} by {formatMonth(target.due)}
      <br />
      {target.paid ? `Paid in ${formatMonth(target.paid)}` : fund.suggestedContribution ? `Suggested this month: ${formatMoney(fund.suggestedContribution)}` : 'Nothing more to save this month'}
    </>
  );
}

/** What each big cost needs, by when, and how far it is (UC-034 to UC-037). */
export function FundsPage() {
  const { budgetId, budget, month, envelopes } = useBudget();
  const [open, setOpen] = useState<Fund | null>(null);
  const report = useQuery(queries.funds(budgetId, month));
  return (
    <Page
      name={`Funds, ${budget.title}`}
      title="Sinking funds"
      above={<MonthSwitcher />}
      lead="Save a little each month for the costs you know are coming."
      aside={
        report.data && (
          <Stats
            items={[
              { label: 'Saved', value: formatMoney(report.data.totals.available), note: `of ${formatMoney(report.data.totals.targetAmount)}` },
              { label: 'Suggested this month', value: formatMoney(report.data.totals.suggestedContribution) },
            ]}
          />
        )
      }
    >
      <Loaded query={report}>
        {({ funds }) =>
          funds.length === 0 ? (
            <Empty title="No sinking funds yet">
              <p>Give a subcategory the type "Sinking fund" and it shows up here. <Link to="/budgets/$budgetId/categories" params={{ budgetId: String(budgetId) }}>Go to categories</Link></p>
            </Empty>
          ) : (
            <div className="envelopes" style={{ gridTemplateColumns: 'repeat(auto-fill, minmax(min(270px, 100%), 1fr))' }}>
              {funds.map((fund) => {
                const info = envelopes.get(fund.subCategoryId);
                const { name, tone } = targetOf(fund)?.paid ? { name: 'Paid', tone: 'solid' } : statuses[fund.status];
                return (
                  <Envelope
                    key={fund.subCategoryId} name={fund.subCategory} icon={info?.icon} position={info?.position ?? 0} amount={fund.available} level={fund.percent ?? 0}
                    detail={describe(fund)} badge={<span className="badge" data-tone={tone}>{name}</span>} onOpen={() => setOpen(fund)}
                  />
                );
              })}
            </div>
          )
        }
      </Loaded>
      {open && (targetOf(open)?.paid
        ? <PaidFund fund={open} onClose={() => setOpen(null)} />
        : <FundForm fund={current(report.data?.funds, open, (one) => one.subCategoryId)} onClose={() => setOpen(null)} />)}
    </Page>
  );
}
