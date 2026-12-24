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
import { SpendingChart, type SpendingBar } from './SpendingChart';
import { areSavings } from './tones';

const route = getRouteApi('/budgets/$budgetId/reports');
const views = [{ value: 'table', label: 'Table' }, { value: 'chart', label: 'Chart' }];
const groupings = [{ value: 'category', label: 'Categories' }, { value: 'subcategory', label: 'Subcategories' }];

function Figures({ of }: { of: Schemas['YearToDateTotals'] }) {
  return [of.carriedIntoYear, of.assignedYtd, of.spentYtd, of.availableAtEnd].map((amount, index) => (
    <td key={index} className={amount < 0 ? 'number danger' : 'number'}>{formatMoney(amount)}</td>
  ));
}

type YearCategory = Schemas['YearToDateReport']['categories'][number];

const barOf = (totals: Schemas['YearToDateTotals'], savings: boolean) => ({ spent: totals.spentYtd, assigned: sumMoney([totals.carriedIntoYear, totals.assignedYtd]), savings });
const categoryBar = ({ categoryId, category, subtotal, subCategories }: YearCategory): SpendingBar => ({ key: categoryId, label: category, title: category, ...barOf(subtotal, areSavings(subCategories)) });
const envelopeBars = ({ category, subCategories }: YearCategory): SpendingBar[] =>
  subCategories.map((envelope) => ({ key: envelope.subCategoryId, label: envelope.subCategory, title: `${category}, ${envelope.subCategory}`, ...barOf(envelope, areSavings([envelope])) }));

/** The line counts what came from the year before too: that money is there to be spent. */
function Chart({ categories, by }: { categories: YearCategory[]; by: string }) {
  const { budget } = useBudget();
  const carried = categories.some((category) => category.subCategories.some((envelope) => envelope.carriedIntoYear !== 0));
  return <SpendingChart wide range={budget.healthyRangePercent} line={carried ? 'Assigned and from before' : 'Assigned'} bars={by === 'subcategory' ? categories.flatMap(envelopeBars) : categories.map(categoryBar)} />;
}

/** What the year has added up to, envelope by envelope (UC-032). */
export function YearToDate() {
  const { budgetId, month, tree, envelopes } = useBudget();
  const { view = 'table', by = 'category' } = route.useSearch();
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
        <div className="stack fill">
          <p>
            In {data.year}, {formatMoney(data.poolInYtd)} came into the pool and {formatMoney(data.poolOutYtd)} went out. The months took {formatMoney(data.monthBudgetYtd)}, and {formatMoney(data.poolAtEnd)} is left in it.
          </p>
          <div className="row">
            <SegmentedControl aria-label="View" data={views} value={view} onChange={(to) => void navigate({ search: (previous) => ({ ...previous, view: to === 'chart' ? 'chart' : undefined }), replace: true })} />
            {view === 'chart' && <SegmentedControl aria-label="Group by" data={groupings} value={by} onChange={(to) => void navigate({ search: (previous) => ({ ...previous, by: to === 'subcategory' ? 'subcategory' : undefined }), replace: true })} />}
            {view === 'table' && <Button variant="default" onClick={() => setCollapsed(new Set(allCollapsed ? [] : data.categories.map((category) => category.categoryId)))}>{allCollapsed ? 'Expand all' : 'Collapse all'}</Button>}
          </div>
          {view === 'chart' ? <Chart categories={data.categories} by={by} /> : <div className="table-box" tabIndex={0} role="region" aria-label="Year to date by envelope">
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
