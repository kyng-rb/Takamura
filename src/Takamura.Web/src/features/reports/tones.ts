import { formatMoney } from '../../lib/money';

export type Tone = 'good' | 'bad' | 'onTarget';

export type Spending = {
  spent: number;
  assigned: number;
  /** Money to put away: spending less than assigned is what goes wrong. */
  savings: boolean;
};

type Envelope = { type: 'Regular' | 'Saving' | 'SinkingFund' };

/** Envelopes added up in one bar follow the savings rule only when none of them is an everyday one (DEC-025). */
export const areSavings = (envelopes: Envelope[]) => envelopes.length > 0 && envelopes.every(({ type }) => type !== 'Regular');

const cents = (amount: number) => Math.round(amount * 100);

const isOnTarget = ({ spent, assigned }: Spending, range: number) => assigned > 0 && Math.abs(cents(spent) - cents(assigned)) * 100 <= cents(assigned) * range;

/** How spending went against what was assigned, or null when there was neither (DEC-025). `range` is the budget's healthy range, in percent. */
export function toneOf(spending: Spending, range: number): Tone | null {
  const { spent, assigned, savings } = spending;
  if (isOnTarget(spending, range)) return 'onTarget';
  if (spent === assigned) return null;
  return spent < assigned === savings ? 'bad' : 'good';
}

/** The parts of a bar, from the bottom up: everyday spending is only bad past what was assigned. */
export function partsOf(spending: Spending, range: number): { tone: Tone; amount: number }[] {
  const { spent, savings } = spending;
  const tone = toneOf(spending, range);
  if (spent <= 0 || tone === null) return [];
  if (savings || tone !== 'bad') return [{ tone, amount: spent }];
  const assigned = Math.max(0, spending.assigned);
  return [...(assigned > 0 ? [{ tone: 'good' as const, amount: assigned }] : []), { tone, amount: spent - assigned }];
}

/** The same in words, or null when there is nothing to point out. */
export function verdictOf(spending: Spending, range: number) {
  const { spent, assigned, savings } = spending;
  if (isOnTarget(spending, range)) return 'On target';
  if (spent > assigned) return `Over by ${formatMoney(spent - assigned)}`;
  return savings && spent < assigned ? `Short by ${formatMoney(assigned - spent)}` : null;
}
