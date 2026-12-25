import type { Schemas } from '../../api/client';
import { formatDate, formatMoment } from '../../lib/month';
import { frequencyNames } from '../schedules/frequency';

type Item = Schemas['HistoryItem'];

/** The names ?entity= accepts (AuditTrail.Entities on the server), as people say them. */
export const entityNames: Record<string, string> = {
  Allocation: 'assignment', MonthBudget: 'month budget', PoolEntry: 'pool entry', Bill: 'bill', BillImage: 'bill photo', Category: 'category', SubCategory: 'subcategory',
  SinkingFundTarget: 'fund target', ScheduledBill: 'scheduled bill', Member: 'member', Invitation: 'invitation', Budget: 'budget', ExchangeRate: 'exchange rate',
};

const verbs: Record<Schemas['AuditAction'], string> = { Created: 'Created', Updated: 'Changed', Deleted: 'Deleted' };

export const sentence = (item: Item) => `${verbs[item.action]} ${entityNames[item.entity] ?? item.entity.toLowerCase()} ${item.entityId}`;

export type Change = { field: string; before: unknown; after: unknown };

const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

/**
 * What an entry changed (UC-041): { field: [old, new] } for an update, { field: value } for a created or deleted row.
 * "lines" is always [before, after], whatever the action. Anything else is read as nothing changed, never as an error.
 */
export function readChanges(action: Item['action'], changes: unknown): Change[] {
  if (!isRecord(changes)) return [];
  return Object.entries(changes).map(([field, value]): Change => {
    const pair = Array.isArray(value) && value.length === 2 ? value : null;
    if (action === 'Updated') return pair ? { field, before: pair[0], after: pair[1] } : { field, before: undefined, after: value };
    const side = field === 'lines' && pair ? pair[action === 'Created' ? 1 : 0] : value;
    return { field, before: side, after: side };
  });
}

/** "originalCurrency" as "Original currency". */
export function fieldLabel(field: string) {
  const words = field.replace(/([A-Z])/g, ' $1').toLowerCase().replace(/^sub category/, 'subcategory').replace(/ id$/, '');
  return words.charAt(0).toUpperCase() + words.slice(1);
}

const hasOffset = /(Z|[+-]\d\d:\d\d)$/;

function scalar(value: unknown) {
  if (value === null || value === undefined || value === '') return 'None';
  if (typeof value === 'boolean') return value ? 'Yes' : 'No';
  if (typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value)) return formatDate(value);
  if (typeof value === 'string' && /^\d{4}-\d{2}-\d{2}T/.test(value)) return formatMoment(hasOffset.test(value) ? value : `${value}Z`);
  return typeof value === 'object' ? JSON.stringify(value) : String(value);
}

function lineText(line: unknown, envelopeName: (id: number) => string | undefined) {
  if (!isRecord(line)) return scalar(line);
  const id = Number(line.subCategoryId);
  const name = envelopeName(id) ?? `Subcategory ${id}`;
  const parts = [`${name}: ${scalar(line.originalAmount ?? line.amount)}`];
  if (line.description) parts.push(`(${String(line.description)})`);
  if (line.quantity) parts.push(`× ${String(line.quantity)}`);
  return parts.join(' ');
}

/** A value as lines of text: one for a plain value, one per line for a bill's lines. */
export function valueText(field: string, value: unknown, envelopeName: (id: number) => string | undefined): string[] {
  if (field === 'lines' && Array.isArray(value)) return value.length === 0 ? ['None'] : value.map((line) => lineText(line, envelopeName));
  if (field === 'subCategoryId' && typeof value === 'number') return [envelopeName(value) ?? scalar(value)];
  if (field === 'frequency') return [frequencyNames[value as keyof typeof frequencyNames] ?? scalar(value)];
  return [scalar(value)];
}
