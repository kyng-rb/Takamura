import type { Schemas } from '../../api/client';
import { formatDate } from '../../lib/month';

type Frequency = Schemas['ScheduleFrequency'];

/** How often a scheduled bill repeats (UC-030), as people say it. */
export const frequencyNames: Record<Frequency, string> = {
  Once: 'Once', Weekly: 'Every week', EveryTwoWeeks: 'Every 2 weeks', Monthly: 'Every month', EverySixMonths: 'Every 6 months', Yearly: 'Every year',
};

export const frequencies = Object.entries(frequencyNames).map(([value, label]) => ({ value, label }));

const part = (date: string, options: Intl.DateTimeFormatOptions) => new Intl.DateTimeFormat('en-US', { ...options, timeZone: 'UTC' }).format(new Date(`${date}T00:00:00Z`));

/** When a schedule repeats, in words. For a month, day 0 is the last one. */
export function repeatsOn({ frequency, dayOfMonth, startDate }: Pick<Schemas['ScheduledBillItem'], 'frequency' | 'dayOfMonth' | 'startDate'>) {
  const name = frequencyNames[frequency];
  switch (frequency) {
    case 'Once': return name;
    case 'Monthly': return dayOfMonth === 0 ? 'Last day of each month' : `Day ${dayOfMonth} of each month`;
    case 'EverySixMonths': return `${name} from ${formatDate(startDate)}`;
    case 'Yearly': return `${name} on ${part(startDate, { month: 'short', day: 'numeric' })}`;
    default: return `${name} on ${part(startDate, { weekday: 'long' })}`;
  }
}
