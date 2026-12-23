import { describe, expect, it } from 'vitest';
import { currentMonth, formatDate, formatMonth, monthKey, monthRange, parseMonth, shiftMonth, today } from './month';

describe('months', () => {
  it('moves across years', () => {
    expect(shiftMonth({ year: 2027, month: 1 }, -1)).toEqual({ year: 2026, month: 12 });
    expect(shiftMonth({ year: 2027, month: 12 }, 1)).toEqual({ year: 2028, month: 1 });
  });

  it('reads the month in the address and ignores anything else', () => {
    expect(parseMonth('2027-02')).toEqual({ year: 2027, month: 2 });
    for (const wrong of ['2027-13', '2027-00', '1999-01', 'soon', undefined, 202702]) expect(parseMonth(wrong)).toBeUndefined();
  });

  it('writes keys, labels and the days it covers', () => {
    const february = { year: 2028, month: 2 };
    expect(monthKey(february)).toBe('2028-02');
    expect(formatMonth(february)).toBe('February 2028');
    expect(monthRange(february)).toEqual({ from: '2028-02-01', to: '2028-02-29' });
  });
});

describe('days', () => {
  it('uses GMT-6 whatever the device says (C5)', () => {
    const lateNovember = new Date('2027-12-01T05:59:00Z');
    expect(today(lateNovember)).toBe('2027-11-30');
    expect(currentMonth(lateNovember)).toEqual({ year: 2027, month: 11 });
  });

  it('shows a date without moving it to another day', () => {
    expect(formatDate('2027-02-01')).toBe('Feb 1, 2027');
  });
});
