import { ActionIcon, Button, NumberInput, TextInput } from '@mantine/core';
import { PlusIcon, TrashIcon } from '@phosphor-icons/react';
import type { Schemas } from '../../api/client';
import { useBudget } from '../../app/budget-context';
import { formatMoney, sumMoney, type Currency } from '../../lib/money';
import { EnvelopeSelect, MoneyInput, typedNumber, type Typed } from '../../ui/fields';
import classes from './BillLines.module.css';

export type LineDraft = { key: number; subCategoryId: number | null; amount: Typed; description: string; quantity: Typed };

export const emptyLine = (key: number): LineDraft => ({ key, subCategoryId: null, amount: '', description: '', quantity: '' });

/** Lines the API sent, as a form edits them: in the currency that was paid. */
export const toDrafts = (lines: { position: number; subCategoryId: number; description: string | null; quantity: number | null; originalAmount: number }[]) =>
  lines.map((line): LineDraft => ({ key: line.position, subCategoryId: line.subCategoryId, amount: line.originalAmount, description: line.description ?? '', quantity: line.quantity ?? '' }));

export const toLineInputs = (lines: LineDraft[]): Schemas['BillLineInput'][] =>
  lines.map((line) => ({ subCategoryId: line.subCategoryId, amount: typedNumber(line.amount), description: line.description.trim() || null, quantity: typedNumber(line.quantity) }));

export const totalOf = (lines: LineDraft[]) => sumMoney(lines.map((line) => typedNumber(line.amount) ?? 0));

type Props = { lines: LineDraft[]; onChange: (lines: LineDraft[]) => void; currency: Currency };

/** What was bought, split among subcategories. One line shows only what every bill needs. */
export function BillLines({ lines, onChange, currency }: Props) {
  const { tree } = useBudget();
  const change = (key: number, part: Partial<LineDraft>) => onChange(lines.map((line) => (line.key === key ? { ...line, ...part } : line)));
  const split = lines.length > 1;
  return (
    <div className="stack" role="group" aria-label="Lines">
      {lines.map((line, index) => {
        const label = (name: string) => (index === 0 ? name : `${name}, line ${index + 1}`);
        return (
          <div key={line.key} className={split ? classes.boxed : undefined}>
            <div className={classes.line}>
              <EnvelopeSelect tree={tree} label={label('Subcategory')} value={line.subCategoryId} onChange={(subCategoryId) => change(line.key, { subCategoryId })} />
              <MoneyInput label={label('Amount')} currency={currency} fixedDecimalScale value={line.amount} onChange={(amount) => change(line.key, { amount })} />
              {split && (
                <>
                  <TextInput label={label('Detail')} value={line.description} onChange={(event) => change(line.key, { description: event.currentTarget.value })} />
                  <NumberInput label={label('Quantity')} decimalScale={3} allowNegative={false} value={line.quantity} onChange={(quantity) => change(line.key, { quantity })} />
                </>
              )}
            </div>
            {split && (
              <ActionIcon type="button" aria-label={`Remove line ${index + 1}`} onClick={() => onChange(lines.filter((one) => one.key !== line.key))}><TrashIcon size={20} /></ActionIcon>
            )}
          </div>
        );
      })}
      <div className="row between">
        <Button type="button" variant="default" leftSection={<PlusIcon aria-hidden />} onClick={() => onChange([...lines, emptyLine(Math.max(...lines.map((line) => line.key)) + 1)])}>
          Split into another line
        </Button>
        <p style={{ fontSize: 22, fontWeight: 700 }}><span className="muted small" style={{ fontWeight: 400, marginRight: 10 }}>Total</span>{formatMoney(totalOf(lines), currency)}</p>
      </div>
    </div>
  );
}
