import { SegmentedControl, Select } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { useState } from 'react';
import type { Schemas } from '../../api/client';
import { queries } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoney, sumMoney } from '../../lib/money';
import { formatMonth, parseMonth, shiftMonth } from '../../lib/month';
import { Empty, Loaded } from '../../ui/Page';
import { typeNames } from '../categories/types';
import classes from './Reports.module.css';
import { SpendingChart } from './SpendingChart';
import { areSavings } from './tones';

const groupings = [{ value: 'category', label: 'Categories' }, { value: 'subcategory', label: 'Subcategories' }, { value: 'type', label: 'Types' }];
const ranges = [3, 6, 12, 24].map((count) => ({ value: String(count), label: `Last ${count} months` }));

/** Spending side by side, month by month (UC-039). */
export function MonthComparison() {
  const { budgetId, budget, month, envelopes } = useBudget();
  const savings = areSavings([...envelopes.values()]);
  const [groupBy, setGroupBy] = useState('category');
  const [count, setCount] = useState('6');
  const from = shiftMonth(month, 1 - Number(count));
  const spending = useQuery(queries.spending(budgetId, { fromYear: from.year, fromMonth: from.month, toYear: month.year, toMonth: month.month, groupBy }));
  return (
    <div className="stack" style={{ gap: 24 }}>
      <div className="row">
        <SegmentedControl aria-label="Group by" data={groupings} value={groupBy} onChange={setGroupBy} />
        <Select aria-label="Months" data={ranges} allowDeselect={false} value={count} onChange={(value) => setCount(value!)} w={180} />
      </div>
      <Loaded query={spending} height={320}>
        {(report) => (report.rows.length === 0 ? <Empty title="Nothing was spent in these months" /> : (
          <>
            <SpendingChart decorative range={budget.healthyRangePercent} bars={report.totals.map(({ month: key, spent, assigned }) => ({ key, label: label(key).split(' ')[0]!, title: label(key, 'long'), spent, assigned, savings }))} />
            <Comparison report={report} groupBy={groupBy} />
          </>
        ))}
      </Loaded>
    </div>
  );
}

const nameOf = (row: Schemas['SpendingRow'], groupBy: string) => (groupBy === 'type' ? (typeNames[row.group.name as keyof typeof typeNames] ?? row.group.name) : row.group.name);
const label = (key: string, style: 'long' | 'short' = 'short') => formatMonth(parseMonth(key)!, style);

function Comparison({ report, groupBy }: { report: Schemas['MonthlySpending']; groupBy: string }) {
  const { budgetId } = useBudget();
  const missing = report.totals.reduce((sum, total) => sum + total.missingRateBills, 0);
  // Types mix envelopes of many categories, and bills have no filter for them.
  const filter = groupBy === 'category' ? 'categoryId' : groupBy === 'subcategory' ? 'subCategoryId' : null;
  return (
    <>
      <div className="table-box" tabIndex={0} role="region" aria-label="Spending by month">
        <table className={`table ${classes.wide}`}>
          <thead>
            <tr>
              <th scope="col">Spent</th>
              {report.months.map((key) => <th key={key} scope="col" className="number">{label(key)}</th>)}
              <th scope="col" className="number">Average</th>
            </tr>
          </thead>
          <tbody>
            {report.rows.map((row) => (
              <tr key={String(row.group.id)}>
                <th scope="row">{nameOf(row, groupBy)}</th>
                {row.cells.map(({ spent }, index) => {
                  const key = report.months[index]!;
                  return (
                    <td key={key} className="number">
                      {spent === 0 ? <span className="muted">–</span> : filter === null ? formatMoney(spent) : (
                        <Link to="/budgets/$budgetId/bills" params={{ budgetId: String(budgetId) }} search={{ month: key, [filter]: Number(row.group.id) }} aria-label={`${row.group.name}, ${label(key, 'long')}: ${formatMoney(spent)}`}>{formatMoney(spent)}</Link>
                      )}
                    </td>
                  );
                })}
                <td className="number">{formatMoney(row.averageSpent)}</td>
              </tr>
            ))}
          </tbody>
          <tfoot>
            <tr>
              <th scope="row">Total</th>
              {report.totals.map((total) => <td key={total.month} className="number">{formatMoney(total.spent)}</td>)}
              <td className="number">{formatMoney(sumMoney(report.totals.map((total) => total.spent)) / report.totals.length)}</td>
            </tr>
          </tfoot>
        </table>
      </div>
      {missing > 0 && <p className="danger">{missing} bills in córdobas aren't counted: they have no exchange rate.</p>}
    </>
  );
}
