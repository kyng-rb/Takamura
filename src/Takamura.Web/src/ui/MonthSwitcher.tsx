import { ActionIcon } from '@mantine/core';
import { CaretLeftIcon, CaretRightIcon } from '@phosphor-icons/react';
import { useNavigate } from '@tanstack/react-router';
import { useBudget } from '../app/budget-context';
import { formatMonth, monthKey, shiftMonth, type YearMonth } from '../lib/month';
import { MonthPicker } from './MonthPicker';

/** The month every screen of the budget looks at. It lives in the address. */
export function MonthSwitcher() {
  const { month } = useBudget();
  const navigate = useNavigate();
  const go = (to: YearMonth) => void navigate({ to: '.', search: (previous) => ({ ...previous, month: monthKey(to), page: undefined }) });
  const [before, after] = [shiftMonth(month, -1), shiftMonth(month, 1)];
  return (
    <div className="row" style={{ gap: 0, marginLeft: -12 }}>
      <ActionIcon aria-label={`Go to ${formatMonth(before)}`} onClick={() => go(before)}><CaretLeftIcon size={20} /></ActionIcon>
      <MonthPicker value={month} onChange={go} label="Month" variant="subtle" />
      <ActionIcon aria-label={`Go to ${formatMonth(after)}`} onClick={() => go(after)}><CaretRightIcon size={20} /></ActionIcon>
    </div>
  );
}
