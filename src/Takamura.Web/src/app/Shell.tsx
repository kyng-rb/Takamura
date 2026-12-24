import { ActionIcon, Button, Menu } from '@mantine/core';
import {
  ArrowsLeftRightIcon, ChartBarIcon, ClockCounterClockwiseIcon, DotsThreeIcon, EnvelopeIcon, GearSixIcon, PiggyBankIcon, SlidersHorizontalIcon,
  PlusIcon, ReceiptIcon, RepeatIcon, StackIcon, SquaresFourIcon, UsersIcon, WalletIcon, type Icon,
} from '@phosphor-icons/react';
import { Link, useLocation, type LinkProps } from '@tanstack/react-router';
import type { ReactNode } from 'react';
import type { BudgetView } from './budget-context';

type Item = { label: string; icon: Icon; to: LinkProps['to'] };

const main = [
  { label: 'Month', icon: EnvelopeIcon, to: '/budgets/$budgetId' },
  { label: 'Bills', icon: ReceiptIcon, to: '/budgets/$budgetId/bills' },
  { label: 'Pool', icon: WalletIcon, to: '/budgets/$budgetId/pool' },
  { label: 'Funds', icon: PiggyBankIcon, to: '/budgets/$budgetId/funds' },
  { label: 'Reports', icon: ChartBarIcon, to: '/budgets/$budgetId/reports' },
] satisfies Item[];

const budgetMenu = [
  { label: 'Categories', icon: SquaresFourIcon, to: '/budgets/$budgetId/categories' },
  { label: 'Scheduled bills', icon: RepeatIcon, to: '/budgets/$budgetId/schedules' },
  { label: 'Members', icon: UsersIcon, to: '/budgets/$budgetId/members' },
  { label: 'History', icon: ClockCounterClockwiseIcon, to: '/budgets/$budgetId/history' },
] satisfies Item[];

const everywhere = [
  { label: 'All budgets', icon: StackIcon, to: '/' },
  { label: 'Exchange rates', icon: ArrowsLeftRightIcon, to: '/rates' },
  { label: 'Settings', icon: GearSixIcon, to: '/settings' },
] satisfies Item[];

/** The month goes along on its own (see the router); filters and tabs stay on their screen. */
function useTarget(view: BudgetView | null) {
  return (item: Item) => ({ to: item.to, params: view ? { budgetId: String(view.budgetId) } : {}, search: {} }) as LinkProps;
}

function MoreMenu({ view, children, phone }: { view: BudgetView | null; children: ReactNode; phone?: boolean }) {
  const target = useTarget(view);
  const list = (items: Item[]) =>
    items.map((item) => (
      <Menu.Item key={item.label} leftSection={<item.icon size={20} aria-hidden />} renderRoot={(props) => <Link {...props} {...target(item)} />}>
        {item.label}
      </Menu.Item>
    ));
  return (
    <Menu width={230} position={phone ? 'top-end' : 'bottom-end'} shadow="md" radius="md">
      <Menu.Target>{children}</Menu.Target>
      <Menu.Dropdown>
        {view && phone && list(main.slice(2, 4))}
        {view && list(budgetMenu)}
        {view?.isOwner && <Menu.Item leftSection={<SlidersHorizontalIcon size={20} aria-hidden />} onClick={view.openSettings}>Budget settings</Menu.Item>}
        {view && <Menu.Divider />}
        {list(everywhere)}
      </Menu.Dropdown>
    </Menu>
  );
}

/** What surrounds every screen: the navigation across the top, and a tab bar on a phone. */
export function Shell({ view, children }: { view: BudgetView | null; children: ReactNode }) {
  const target = useTarget(view);
  const { pathname } = useLocation();
  const isMore = [...budgetMenu, ...everywhere].some((item) => pathname === item.to.replace('$budgetId', String(view?.budgetId)));
  const tab = (item: Item) => (
    <Link key={item.label} {...target(item)} activeOptions={{ exact: true, includeSearch: false }}>
      <item.icon size={24} aria-hidden />
      {item.label}
    </Link>
  );

  return (
    <>
      <a className="skip" href="#content">Skip to content</a>
      <header className="band">
        <div className="top">
          <Link to="/" className="brand">Takamura</Link>
          {view && <span className="budget-name">{view.budget.title}</span>}
          <span className="spacer" />
          {view && (
            <nav className="nav" aria-label="Main">
              {main.map((item) => (
                <Link key={item.label} {...target(item)} activeOptions={{ exact: true, includeSearch: false }}>{item.label}</Link>
              ))}
              <MoreMenu view={view}>
                <button type="button" data-active={isMore || undefined}>
                  More <DotsThreeIcon size={20} aria-hidden />
                </button>
              </MoreMenu>
            </nav>
          )}
          {view?.canWrite && (
            <Button className="add" leftSection={<PlusIcon weight="bold" aria-hidden />} onClick={() => view.openBill()}>Add bill</Button>
          )}
          {!view && (
            <MoreMenu view={null}>
              <ActionIcon aria-label="Menu" style={{ marginLeft: 'auto' }}><DotsThreeIcon size={26} weight="bold" /></ActionIcon>
            </MoreMenu>
          )}
        </div>
      </header>
      {children}
      {view && (
        <nav className="tabs" aria-label="Main, phone">
          {main.slice(0, 2).map(tab)}
          {view.canWrite ? (
            <button type="button" className="add-tab" aria-label="Add bill" onClick={() => view.openBill()}><PlusIcon size={26} weight="bold" aria-hidden /></button>
          ) : (
            tab({ label: 'Pool', icon: WalletIcon, to: main[2]!.to })
          )}
          {tab(main[4]!)}
          <MoreMenu view={view} phone>
            <button type="button" data-active={isMore || undefined}><DotsThreeIcon size={24} weight="bold" aria-hidden />More</button>
          </MoreMenu>
        </nav>
      )}
    </>
  );
}
