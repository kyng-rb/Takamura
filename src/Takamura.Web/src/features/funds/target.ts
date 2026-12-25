import type { Schemas } from '../../api/client';

/** The API sends a target's four facts together or not at all; the month it was paid, only once its cycle is closed (UC-037). */
export const targetOf = ({ targetAmount, startYear, startMonth, dueYear, dueMonth, recurrence, closedYear, closedMonth }: Schemas['SinkingFundMonth']) =>
  targetAmount !== null && startYear !== null && startMonth !== null && dueYear !== null && dueMonth !== null
    ? {
        amount: targetAmount, start: { year: startYear, month: startMonth }, due: { year: dueYear, month: dueMonth }, recurrence,
        paid: closedYear !== null && closedMonth !== null ? { year: closedYear, month: closedMonth } : null,
      }
    : null;
