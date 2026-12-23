import { useQuery } from '@tanstack/react-query';
import { Fragment } from 'react';
import type { Schemas } from '../../api/client';
import { queries } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoney } from '../../lib/money';
import { formatMonth } from '../../lib/month';
import { Empty, Loaded } from '../../ui/Page';
import { CategoryIcon } from '../../ui/Picture';
import classes from './Reports.module.css';

function Figures({ of }: { of: Schemas['YearToDateTotals'] }) {
  return [of.carriedIntoYear, of.assignedYtd, of.spentYtd, of.availableAtEnd].map((amount, index) => (
    <td key={index} className={amount < 0 ? 'number danger' : 'number'}>{formatMoney(amount)}</td>
  ));
}

/** What the year has added up to, envelope by envelope (UC-032). */
export function YearToDate() {
  const { budgetId, month, tree, envelopes } = useBudget();
  const report = useQuery(queries.yearToDate(budgetId, month));
  return (
    <Loaded query={report} height={320}>
      {(data) => (data.categories.length === 0 ? <Empty title="No envelopes yet" /> : (
        <div className="stack">
          <p>
            In {data.year}, {formatMoney(data.poolInYtd)} came into the pool and {formatMoney(data.poolOutYtd)} went out. The months took {formatMoney(data.monthBudgetYtd)}, and {formatMoney(data.poolAtEnd)} is left in it.
          </p>
          <div className="table-box" tabIndex={0} role="region" aria-label="Year to date by envelope">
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
                      <th scope="row" style={{ fontWeight: 700 }}><span className="row" style={{ gap: 8, flexWrap: 'nowrap' }}><CategoryIcon of="category" size={20} icon={tree.find((one) => one.id === category.categoryId)?.icon} />{category.category}</span></th>
                      <Figures of={category.subtotal} />
                    </tr>
                    {category.subCategories.map((envelope) => (
                      <tr key={envelope.subCategoryId}>
                        <th scope="row" style={{ fontWeight: 400, paddingLeft: 24 }}><span className="row" style={{ gap: 8, flexWrap: 'nowrap' }}><CategoryIcon size={18} icon={envelopes.get(envelope.subCategoryId)?.icon} />{envelope.subCategory}</span></th>
                        <Figures of={envelope} />
                      </tr>
                    ))}
                  </Fragment>
                ))}
              </tbody>
              <tfoot><tr><th scope="row">Total</th><Figures of={data.totals} /></tr></tfoot>
            </table>
          </div>
        </div>
      ))}
    </Loaded>
  );
}
