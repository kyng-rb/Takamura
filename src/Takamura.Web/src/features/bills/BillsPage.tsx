import { Button, Switch, TextInput } from '@mantine/core';
import { useDebouncedCallback } from '@mantine/hooks';
import { MagnifyingGlassIcon, PlusIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { getRouteApi } from '@tanstack/react-router';
import { useState } from 'react';
import type { Schemas } from '../../api/client';
import { queries } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import type { BillsSearch } from '../../app/router';
import { formatMoney } from '../../lib/money';
import { formatDate, formatMonth, monthRange } from '../../lib/month';
import { EnvelopeSelect } from '../../ui/fields';
import { MonthSwitcher } from '../../ui/MonthSwitcher';
import { Empty, Loaded, Page } from '../../ui/Page';
import { Pager } from '../../ui/Pager';

const route = getRouteApi('/budgets/$budgetId/bills');

/** The bills of the month, or of every month, with filters kept in the address (UC-025). */
export function BillsPage() {
  const { budgetId, budget, month, tree, canWrite, openBill } = useBudget();
  const filters = route.useSearch();
  const navigate = route.useNavigate();
  const filter = (change: Partial<BillsSearch>) => void navigate({ search: (previous) => ({ ...previous, page: undefined, ...change }), replace: true });
  const [text, setText] = useState(filters.search ?? '');
  const search = useDebouncedCallback((value: string) => filter({ search: value.trim() || undefined }), 300);

  const { categoryId, subCategoryId, page = 1, allMonths } = filters;
  const bills = useQuery(queries.bills(budgetId, { ...(allMonths ? {} : monthRange(month)), categoryId, subCategoryId, search: filters.search, page, pageSize: 50 }));
  const category = tree.find((one) => one.id === categoryId);
  const isFiltered = Boolean(categoryId ?? subCategoryId ?? filters.search);

  return (
    <Page
      name={`Bills, ${budget.title}`}
      title={allMonths ? 'Bills in every month' : `Bills in ${formatMonth(month)}`}
      above={<MonthSwitcher />}
      lead={bills.data && `${bills.data.totalCount} ${bills.data.totalCount === 1 ? 'bill' : 'bills'}, ${formatMoney(bills.data.spent)} spent`}
    >
      <div className="row" role="search">
        <TextInput
          aria-label="Search bills"
          placeholder="Merchant or description"
          leftSection={<MagnifyingGlassIcon size={18} aria-hidden />}
          style={{ flex: '1 1 220px' }}
          value={text}
          onChange={(event) => {
            setText(event.currentTarget.value);
            search(event.currentTarget.value);
          }}
        />
        <EnvelopeSelect aria-label="Filter by subcategory" placeholder="Every subcategory" clearable style={{ flex: '1 1 220px' }} tree={tree} value={subCategoryId ?? null} onChange={(id) => filter({ subCategoryId: id ?? undefined })} />
        <Switch label="Every month" checked={allMonths ?? false} onChange={(event) => filter({ allMonths: event.currentTarget.checked || undefined })} />
        {category && <Button variant="default" onClick={() => filter({ categoryId: undefined })}>{category.description} ×</Button>}
      </div>
      <Loaded query={bills}>
        {(list) =>
          list.items.length === 0 ? (
            <Empty title={isFiltered ? 'No bill matches these filters' : 'No bills yet'}>
              {canWrite && <Button style={{ alignSelf: 'start' }} leftSection={<PlusIcon weight="bold" aria-hidden />} onClick={() => openBill()}>Add bill</Button>}
            </Empty>
          ) : (
            <>
              <Table items={list.items} onOpen={openBill} inPart={Boolean(categoryId ?? subCategoryId)} />
              <Pager {...list} onChange={(to) => filter({ page: to })} />
            </>
          )
        }
      </Loaded>
    </Page>
  );
}

/** With a category filter, a bill counts only for the lines in it. */
function Table({ items, onOpen, inPart }: { items: Schemas['BillListItem'][]; onOpen: (id: number) => void; inPart: boolean }) {
  return (
    <div className="table-box">
      <table className="table cards">
        <thead>
          <tr>
            <th scope="col">Merchant</th>
            <th scope="col">Date</th>
            <th scope="col">Description</th>
            <th scope="col">Paid</th>
            <th scope="col" className="number">Amount</th>
          </tr>
        </thead>
        <tbody>
          {items.map((bill) => (
            <tr key={bill.id}>
              <th scope="row">
                <button type="button" className="link-button" aria-label={`Open bill from ${bill.merchant}, ${formatDate(bill.date)}`} onClick={() => onOpen(bill.id)}>{bill.merchant}</button>
              </th>
              <td data-label="Date" style={{ whiteSpace: 'nowrap' }}>{formatDate(bill.date)}</td>
              <td data-label="Description">{bill.description}</td>
              <td data-label="Paid" className="muted small">
                <span>
                  {formatMoney(bill.originalTotal, bill.originalCurrency)}
                  {bill.createdBy && ` by ${bill.createdBy.displayName}`}
                </span>
              </td>
              <td data-label="Amount" className="number">
                {bill.missingRate ? <span className="badge" data-tone="danger">No rate</span> : <strong>{formatMoney((inPart ? bill.amount : bill.total) ?? 0)}</strong>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
