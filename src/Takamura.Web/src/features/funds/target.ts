import type { Schemas } from '../../api/client';

/** The API sends a target's four facts together or not at all. */
export const targetOf = ({ targetAmount, startYear, startMonth, dueYear, dueMonth, recurrence }: Schemas['SinkingFundMonth']) =>
  targetAmount !== null && startYear !== null && startMonth !== null && dueYear !== null && dueMonth !== null
    ? { amount: targetAmount, start: { year: startYear, month: startMonth }, due: { year: dueYear, month: dueMonth }, recurrence }
    : null;
