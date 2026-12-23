export type Currency = 'USD' | 'NIO';

const signs: Record<Currency, string> = { USD: '$', NIO: 'C$' };
const digits = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

const cents = (amount: number) => Math.round(amount * 100);

export function formatMoney(amount: number, currency: Currency = 'USD') {
  const rounded = cents(amount) / 100;
  return `${rounded < 0 ? '−' : ''}${signs[currency]}${digits.format(Math.abs(rounded))}`;
}

export const currencySign = (currency: Currency) => signs[currency];

/** Adds in cents: 0.1 + 0.2 is 0.3. */
export const sumMoney = (amounts: (number | undefined)[]) => amounts.reduce<number>((total, amount) => total + cents(amount ?? 0), 0) / 100;
