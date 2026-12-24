import { Tabs } from '@mantine/core';
import { getRouteApi } from '@tanstack/react-router';
import { useBudget } from '../../app/budget-context';
import { formatMonth } from '../../lib/month';
import { MonthSwitcher } from '../../ui/MonthSwitcher';
import { Page } from '../../ui/Page';
import { MonthComparison } from './MonthComparison';
import { YearToDate } from './YearToDate';

const route = getRouteApi('/budgets/$budgetId/reports');

/** The open tab is in the address, so a budget can open on its year to date. */
export function ReportsPage() {
  const { tab = 'months' } = route.useSearch();
  const navigate = route.useNavigate();
  const { budget, month } = useBudget();
  return (
    <Page name={`Reports, ${budget.title}`} title="Reports" above={<MonthSwitcher />} lead={`Up to ${formatMonth(month)}.`}>
      <Tabs value={tab} onChange={(to) => void navigate({ search: (previous) => ({ ...previous, tab: to === 'year' ? 'year' : undefined }), replace: true })} keepMounted={false} className="fill" color="var(--ink)">
        <Tabs.List mb={24}>
          <Tabs.Tab value="months" fz={16} fw={600}>Compare months</Tabs.Tab>
          <Tabs.Tab value="year" fz={16} fw={600}>Year to date</Tabs.Tab>
        </Tabs.List>
        <Tabs.Panel value="months"><MonthComparison /></Tabs.Panel>
        <Tabs.Panel value="year" className="fill"><YearToDate /></Tabs.Panel>
      </Tabs>
    </Page>
  );
}
