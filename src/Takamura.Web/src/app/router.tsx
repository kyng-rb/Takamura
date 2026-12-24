import { createRootRoute, createRoute, createRouter, lazyRouteComponent, Link, Outlet, retainSearchParams, type RouterHistory } from '@tanstack/react-router';
import { monthKey, parseMonth } from '../lib/month';
import { Empty, Failed, Page } from '../ui/Page';
import { BudgetLayout } from './BudgetLayout';
import { Shell } from './Shell';

const root = createRootRoute({
  notFoundComponent: () => (
    <Shell view={null}>
      <Page title="Page not found">
        <Empty title="There is nothing at this address"><Link to="/">See your budgets</Link></Empty>
      </Page>
    </Shell>
  ),
  errorComponent: ({ error, reset }) => (
    <main id="content" className="page"><Failed error={error as Error} retry={reset} /></main>
  ),
});

/** Screens outside a budget share the navigation. */
const outside = createRoute({ getParentRoute: () => root, id: 'outside', component: () => <Shell view={null}><Outlet /></Shell> });
const budgets = createRoute({ getParentRoute: () => outside, path: '/', component: lazyRouteComponent(() => import('../features/budgets/BudgetsPage'), 'BudgetsPage') });
const rates = createRoute({ getParentRoute: () => outside, path: '/rates', component: lazyRouteComponent(() => import('../features/rates/RatesPage'), 'RatesPage') });
const settings = createRoute({ getParentRoute: () => outside, path: '/settings', component: lazyRouteComponent(() => import('../features/settings/SettingsPage'), 'SettingsPage') });
const join = createRoute({ getParentRoute: () => outside, path: '/join', component: lazyRouteComponent(() => import('../features/members/JoinPage'), 'JoinPage') });

export type BudgetSearch = { month?: string };

const budget = createRoute({
  getParentRoute: () => root,
  path: '/budgets/$budgetId',
  // The month stays in the address from one screen to the next; one that isn't a month is dropped.
  validateSearch: (search: Record<string, unknown>): BudgetSearch => {
    const month = parseMonth(search.month);
    return month ? { month: monthKey(month) } : {};
  },
  search: { middlewares: [retainSearchParams(['month'])] },
  component: BudgetLayout,
});

export type BillsSearch = BudgetSearch & { categoryId?: number; subCategoryId?: number; search?: string; allMonths?: boolean; page?: number };
const positive = (value: unknown) => (Number.isInteger(value) && (value as number) > 0 ? (value as number) : undefined);

const month = createRoute({ getParentRoute: () => budget, path: '/', component: lazyRouteComponent(() => import('../features/month/MonthPage'), 'MonthPage') });
const bills = createRoute({
  getParentRoute: () => budget,
  path: '/bills',
  validateSearch: (search: Record<string, unknown>): BillsSearch => ({
    categoryId: positive(search.categoryId),
    subCategoryId: positive(search.subCategoryId),
    search: search.search === undefined || search.search === '' ? undefined : String(search.search),
    allMonths: search.allMonths === true || undefined,
    page: positive(search.page),
  }),
  component: lazyRouteComponent(() => import('../features/bills/BillsPage'), 'BillsPage'),
});
const pool = createRoute({ getParentRoute: () => budget, path: '/pool', component: lazyRouteComponent(() => import('../features/pool/PoolPage'), 'PoolPage') });
const funds = createRoute({ getParentRoute: () => budget, path: '/funds', component: lazyRouteComponent(() => import('../features/funds/FundsPage'), 'FundsPage') });
export type ReportsSearch = BudgetSearch & { tab?: 'year'; view?: 'chart'; by?: 'subcategory' };
const reports = createRoute({
  getParentRoute: () => budget,
  path: '/reports',
  // Comparing months and the table are what an address without them shows.
  validateSearch: (search: Record<string, unknown>): ReportsSearch => ({ tab: search.tab === 'year' ? 'year' : undefined, view: search.view === 'chart' ? 'chart' : undefined, by: search.by === 'subcategory' ? 'subcategory' : undefined }),
  component: lazyRouteComponent(() => import('../features/reports/ReportsPage'), 'ReportsPage'),
});
const categories = createRoute({ getParentRoute: () => budget, path: '/categories', component: lazyRouteComponent(() => import('../features/categories/CategoriesPage'), 'CategoriesPage') });
const schedules = createRoute({ getParentRoute: () => budget, path: '/schedules', component: lazyRouteComponent(() => import('../features/schedules/SchedulesPage'), 'SchedulesPage') });
const members = createRoute({ getParentRoute: () => budget, path: '/members', component: lazyRouteComponent(() => import('../features/members/MembersPage'), 'MembersPage') });
const history = createRoute({ getParentRoute: () => budget, path: '/history', component: lazyRouteComponent(() => import('../features/history/HistoryPage'), 'HistoryPage') });

const routeTree = root.addChildren([
  outside.addChildren([budgets, rates, settings, join]),
  budget.addChildren([month, bills, pool, funds, reports, categories, schedules, members, history]),
]);

export const buildRouter = (history?: RouterHistory) => createRouter({ routeTree, history, defaultPreload: 'intent', scrollRestoration: true });

declare module '@tanstack/react-router' {
  interface Register {
    router: ReturnType<typeof buildRouter>;
  }
}
