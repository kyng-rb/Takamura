import { Button, SegmentedControl, UnstyledButton } from '@mantine/core';
import { CaretDownIcon, CaretRightIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { getRouteApi } from '@tanstack/react-router';
import { Fragment, useState } from 'react';
import type { Schemas } from '../../api/client';
import { queries } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoney, sumMoney } from '../../lib/money';
import { formatMonth } from '../../lib/month';
import { Empty, Loaded } from '../../ui/Page';
import { CategoryIcon } from '../../ui/Picture';
import classes from './Reports.module.css';
import { SpendingChart } from './SpendingChart';

const route = getRouteApi('/budgets/$budgetId/reports');
const views = [{ value: 'table', label: 'Table' }, { value: 'chart', label: 'Chart' }];

function Figures({ of }: { of: Schemas['YearToDateTotals'] }) {
  return [of.carriedIntoYear, of.assignedYtd, of.spentYtd, of.availableAtEnd].map((amount, index) => (
    <td key={index} className={amount < 0 ? 'number danger' : 'number'}>{formatMoney(amount)}</td>
  ));
}

/** The line counts what came from the year before, so a bar turns red exactly when its category has nothing left. */
function Chart({ categories }: { categories: Schemas['YearToDateReport']['categories'] }) {
  const carried = categories.some((category) => category.subtotal.carriedIntoYear !== 0);
  return (
    <SpendingChart
      wide
      line={carried ? 'Assigned and from before' : 'Assigned'}
      bars={categories.map(({ categoryId, category, subtotal }) => ({ key: categoryId, label: category, title: category, spent: subtotal.spentYtd, assigned: sumMoney([subtotal.carriedIntoYear, subtotal.assignedYtd]) }))}
    />
  );
}

/** What the year has added up to, envelope by envelope (UC-032). */
export function YearToDate() {
  const { budgetId, month, tree, envelopes } = useBudget();
  const { view = 'table' } = route.useSearch();
  const navigate = route.useNavigate();
  const report = useQuery(queries.yearToDate(budgetId, month));
  const [collapsed, setCollapsed] = useState<ReadonlySet<number>>(new Set());
  const toggle = (id: number) => setCollapsed((before) => (before.has(id) ? new Set([...before].filter((one) => one !== id)) : new Set([...before, id])));
  return (
    <Loaded query={report} height={320}>
      {(data) => {
        if (data.categories.length === 0) return <Empty title="No envelopes yet" />;
        const allCollapsed = data.categories.every((category) => collapsed.has(category.categoryId));
        return (
        <div className="stack">
          <p>
            In {data.year}, {formatMoney(data.poolInYtd)} came into the pool and {formatMoney(data.poolOutYtd)} went out. The months took {formatMoney(data.monthBudgetYtd)}, and {formatMoney(data.poolAtEnd)} is left in it.
          </p>
          <div className="row">
            <SegmentedControl aria-label="View" data={views} value={view} onChange={(to) => void navigate({ search: (previous) => ({ ...previous, view: to === 'chart' ? 'chart' : undefined }), replace: true })} />
            {view === 'table' && <Button variant="default" onClick={() => setCollapsed(new Set(allCollapsed ? [] : data.categories.map((category) => category.categoryId)))}>{allCollapsed ? 'Expand all' : 'Collapse all'}</Button>}
          </div>
          {view === 'chart' ? <Chart categories={data.categories} /> : <div className="table-box" tabIndex={0} role="region" aria-label="Year to date by envelope">
            <table className={`table ${classes.wide}`}>
              <caption className="visually-hidden">January to {formatMonth(month)}</caption>
              <thead>
                <tr>
                  <th scope="col">Envelope</th>
                  <th scope="col" className="number">From before</th><th scope="col" className="number">Assigned</th><th scope="col" className="number">Spent</th><th scope="col" className="number">Available</th>
                </tr>
              </thead>
              <tbody>
                {data.categories.map((category) => (
                  <Fragment key={category.categoryId}>
                    <tr style={{ fontWeight: 700 }}>
                      <th scope="row" style={{ fontWeight: 700 }}>
                        <UnstyledButton className={classes.toggle} aria-expanded={!collapsed.has(category.categoryId)} onClick={() => toggle(category.categoryId)}>
                          {collapsed.has(category.categoryId) ? <CaretRightIcon size={16} aria-hidden /> : <CaretDownIcon size={16} aria-hidden />}
                          <CategoryIcon of="category" size={20} icon={tree.find((one) => one.id === category.categoryId)?.icon} />{category.category}
                        </UnstyledButton>
                      </th>
                      <Figures of={category.subtotal} />
                    </tr>
                    {!collapsed.has(category.categoryId) && category.subCategories.map((envelope) => (
                      <tr key={envelope.subCategoryId}>
                        <th scope="row" style={{ fontWeight: 400, paddingLeft: 36 }}><span className="row" style={{ gap: 8, flexWrap: 'nowrap' }}><CategoryIcon size={18} icon={envelopes.get(envelope.subCategoryId)?.icon} />{envelope.subCategory}</span></th>
                        <Figures of={envelope} />
                      </tr>
                    ))}
                  </Fragment>
                ))}
              </tbody>
              <tfoot><tr><th scope="row">Total</th><Figures of={data.totals} /></tr></tfoot>
            </table>
          </div>}
        </div>
        );
      }}
    </Loaded>
  );
}
