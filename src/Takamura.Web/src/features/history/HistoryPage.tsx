import { Select } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { queries } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoment } from '../../lib/month';
import { DateInput } from '../../ui/fields';
import { Empty, Loaded, Page } from '../../ui/Page';
import { Pager } from '../../ui/Pager';
import { ChangeDetails } from './ChangeDetails';
import { entityNames, sentence } from './changes';

const entities = Object.entries(entityNames).map(([value, label]) => ({ value, label: label.charAt(0).toUpperCase() + label.slice(1) }));
const pageSize = 50;

/** Who created, changed or deleted what, newest first (UC-041). */
export function HistoryPage() {
  const { budgetId, budget } = useBudget();
  const [filters, setFilters] = useState({ entity: null as string | null, from: '', to: '' });
  const [page, setPage] = useState(1);
  const filter = (part: Partial<typeof filters>) => {
    setFilters({ ...filters, ...part });
    setPage(1);
  };
  const history = useQuery(queries.history(budgetId, { entity: filters.entity ?? undefined, from: filters.from || undefined, to: filters.to || undefined, page, pageSize }));

  return (
    <Page name={`History, ${budget.title}`} title="History" lead="Who created, changed or deleted what, newest first. Exchange rates show here too, because they change bills in córdobas.">
      <div className="row" role="search">
        <Select label="What changed" placeholder="Everything" data={entities} value={filters.entity} clearable onChange={(entity) => filter({ entity })} />
        <DateInput label="From" value={filters.from} onChange={(event) => filter({ from: event.currentTarget.value })} />
        <DateInput label="To" value={filters.to} onChange={(event) => filter({ to: event.currentTarget.value })} />
      </div>
      <Loaded query={history}>
        {(list) =>
          list.items.length === 0 ? (
            <Empty title="Nothing here" />
          ) : (
            <>
              <div className="table-box">
                <table className="table cards">
                  <thead>
                    <tr>
                      <th scope="col">When</th>
                      <th scope="col">Who</th>
                      <th scope="col">What</th>
                    </tr>
                  </thead>
                  <tbody>
                    {list.items.map((item, index) => (
                      <tr key={`${list.page}-${index}`}>
                        <th scope="row" style={{ whiteSpace: 'nowrap' }}>{formatMoment(item.at)}</th>
                        <td data-label="Who">{item.user?.displayName ?? 'Automatic'}</td>
                        <td data-label="What">
                          <div className="stack" style={{ gap: 6 }}>
                            <span>{sentence(item)}</span>
                            <ChangeDetails item={item} />
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pager {...list} onChange={setPage} />
            </>
          )
        }
      </Loaded>
    </Page>
  );
}
