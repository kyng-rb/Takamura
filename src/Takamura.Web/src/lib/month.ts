export type YearMonth = { year: number; month: number };

const pad = (value: number) => String(value).padStart(2, '0');

export const monthKey = ({ year, month }: YearMonth) => `${year}-${pad(month)}`;

/** The month in an address, "2027-02". Anything else is undefined. The API takes years 2000 to 2100 (C5). */
export function parseMonth(value: unknown): YearMonth | undefined {
  const match = typeof value === 'string' ? /^(2[01]\d\d)-(0[1-9]|1[0-2])$/.exec(value) : null;
  return match && Number(match[1]) <= 2100 ? { year: Number(match[1]), month: Number(match[2]) } : undefined;
}

export function shiftMonth({ year, month }: YearMonth, by: number): YearMonth {
  const index = year * 12 + (month - 1) + by;
  return { year: Math.floor(index / 12), month: (index % 12) + 1 };
}

export const formatMonth = ({ year, month }: YearMonth, style: 'long' | 'short' = 'long') =>
  new Intl.DateTimeFormat('en-US', { month: style, year: 'numeric', timeZone: 'UTC' }).format(Date.UTC(year, month - 1, 1));

export function monthRange(month: YearMonth) {
  const last = new Date(Date.UTC(month.year, month.month, 0)).getUTCDate();
  return { from: `${monthKey(month)}-01`, to: `${monthKey(month)}-${pad(last)}` };
}

/** Today in GMT-6 for everyone (C5), as the API counts it: "2027-02-14". */
export const today = (now = new Date()) => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Managua' }).format(now);

export const currentMonth = (now = new Date()): YearMonth => parseMonth(today(now).slice(0, 7))!;

/** A date without time, read as UTC so it never moves to another day. */
export const formatDate = (date: string) =>
  new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' }).format(new Date(`${date}T00:00:00Z`));

/** A moment, on the budget's clock (GMT-6). */
export const formatMoment = (moment: string) =>
  new Intl.DateTimeFormat('en-US', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'America/Managua' }).format(new Date(moment));
