/** Where opening a budget lands: the year to date, charted by subcategory. */
export const openBudget = (budgetId: number) => ({ to: '/budgets/$budgetId/reports', params: { budgetId: String(budgetId) }, search: { tab: 'year', view: 'chart', by: 'subcategory' } }) as const;
