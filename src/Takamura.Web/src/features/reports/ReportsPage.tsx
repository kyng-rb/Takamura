import { Tabs } from '@mantine/core';
import { useBudget } from '../../app/budget-context';
import { formatMonth } from '../../lib/month';
import { MonthSwitcher } from '../../ui/MonthSwitcher';
import { Page } from '../../ui/Page';
import { MonthComparison } from './MonthComparison';
import { YearToDate } from './YearToDate';

export function ReportsPage() {
  const { budget, month } = useBudget();
  return (
    <Page name={`Reports, ${budget.title}`} title="Reports" above={<MonthSwitcher />} lead={`Up to ${formatMonth(month)}.`}>
      <Tabs defaultValue="months" keepMounted={false} color="var(--ink)">
        <Tabs.List mb={24}>
          <Tabs.Tab value="months" fz={16} fw={600}>Compare months</Tabs.Tab>
          <Tabs.Tab value="year" fz={16} fw={600}>Year to date</Tabs.Tab>
        </Tabs.List>
        <Tabs.Panel value="months"><MonthComparison /></Tabs.Panel>
        <Tabs.Panel value="year"><YearToDate /></Tabs.Panel>
      </Tabs>
    </Page>
  );
}
