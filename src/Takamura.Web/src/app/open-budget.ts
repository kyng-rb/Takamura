/** Where opening a budget lands: what the year has added up to. */
export const openBudget = (budgetId: number) => ({ to: '/budgets/$budgetId/reports', params: { budgetId: String(budgetId) }, search: { tab: 'year' } }) as const;
