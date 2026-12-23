import { describe, expect, it } from 'vitest';
import { formatMoney, sumMoney } from './money';

describe('money', () => {
  it('shows dollars and córdobas with their own sign', () => {
    expect(formatMoney(1234.5)).toBe('$1,234.50');
    expect(formatMoney(1830, 'NIO')).toBe('C$1,830.00');
  });

  it('puts the minus before the currency sign', () => {
    expect(formatMoney(-14.5)).toBe('−$14.50');
  });

  it('never shows a negative zero', () => {
    expect(formatMoney(-0.001)).toBe('$0.00');
  });

  it('adds amounts in cents, so no fraction is left over', () => {
    expect(sumMoney([0.1, 0.2])).toBe(0.3);
    expect(sumMoney([1464, undefined, 366])).toBe(1830);
  });
});
