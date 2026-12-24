import { createContext, useContext } from 'react';
import type { Schemas } from '../api/client';
import type { YearMonth } from '../lib/month';

export type EnvelopeInfo = Schemas['SubCategoryNode'] & { category: Schemas['CategoryNode']; position: number };

export type BudgetView = {
  budgetId: number;
  budget: Schemas['BudgetSummary'];
  month: YearMonth;
  /** Owners and editors change data; viewers and archived budgets only read (C2). */
  canWrite: boolean;
  isOwner: boolean;
  tree: Schemas['CategoryNode'][];
  /** Every subcategory by id, with its category and the color position it shares with it. */
  envelopes: Map<number, EnvelopeInfo>;
  /** Opens the bill form: empty, or on a bill already recorded. */
  openBill: (billId?: number) => void;
  /** Opens what the owner can change of the budget itself. */
  openSettings: () => void;
};

export const BudgetContext = createContext<BudgetView | null>(null);

export function useBudget() {
  const view = useContext(BudgetContext);
  if (!view) throw new Error('useBudget needs a page inside a budget');
  return view;
}

export const indexEnvelopes = (tree: Schemas['CategoryNode'][]) =>
  new Map(tree.flatMap((category, position) => category.subCategories.map((sub): [number, EnvelopeInfo] => [sub.id, { ...sub, category, position }])));
