# Takamura

Internal guide to what Takamura is, what it does, and where it stops. Check a change against this page before building it.

## Purpose

A personal budgeting tool that gives every dollar of a month's budget a job before the month starts and carries each month's results into the next, so the plan always matches real life.

## Core rules

1. **Pool and month budget:** income received goes into a **pool**. Each month gets a **month budget** taken from the pool, and that budget is assigned exactly, no more and no less: month budget minus assignments equals zero. A month can only be closed once that holds. Whatever stays in the pool waits for later months. The pool can never be negative. Savings, debt payments and future costs count as assignments.
2. **If it is not assigned, it is not spent.** When plans change, move money between categories. An unexpected cost takes its money from the pool into a category first. Never spend unassigned money.
3. **Rollover:** each category's balance carries into the next month.

   ```
   Available at month end = carried in + assigned this month − spent this month
   ```

   Unspent money stays with its purpose. Overspending lowers next month's balance until it is covered.
4. **Sinking funds:** an annual or occasional cost is budgeted monthly (yearly amount ÷ 12, or remaining amount ÷ months left) and rolls over until it is paid. These funds are grouped apart from everyday spending.

## In scope

- Several users, each with their own budgets. A budget can be shared with other users as Owner, Editor or Viewer.
- One currency per budget (USD by default). Income and bills can be entered in another currency; they are converted to the budget's currency with an exchange rate entered by hand, and keep the rate they were saved with.
- Categories and subcategories. Every amount belongs to a subcategory.
- A pool of received income, a budget per month taken from it, and monthly allocations typed as Income, Outcome or Saving.
- Bills recorded against a subcategory and a budget.
- Balances per subcategory and month, including rollover and year-to-date.

## Out of scope

- Envelopes in more than one currency inside one budget, or revaluing money already converted.
- Automatic exchange-rate feeds.
- Investments, net worth or financial advice.
- Bank connections or automatic transaction import. Data is entered by hand.
- Moving real money. Takamura plans and records; it never pays.

Anything outside these lines needs an explicit decision before work starts.

## Success looks like

- Every month's budget is fully assigned before the month starts, and the pool never goes negative.
- Every category's available amount is clear and accurate at any time.
- Irregular costs are paid from the funds built for them.
- Month-to-month changes reflect real spending, not payment timing.

## For developers

Setup, architecture and conventions live in [CLAUDE.md](CLAUDE.md).
