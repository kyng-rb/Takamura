import { Button, TextInput } from '@mantine/core';
import { ReceiptIcon } from '@phosphor-icons/react';
import { Link } from '@tanstack/react-router';
import { useState } from 'react';
import type { Schemas } from '../../api/client';
import { useBudget } from '../../app/budget-context';
import { formatMoney } from '../../lib/money';
import { formatMonth, monthKey } from '../../lib/month';
import { MoneyInput, typedNumber, type Typed } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';
import { Loaded } from '../../ui/Page';
import { useAllocations } from './use-allocations';

type Props = { envelope: Schemas['EnvelopeBalance']; canAssign: boolean; onClose: () => void };

/** One envelope: how its balance adds up, and what the month gives it. */
export function EnvelopeForm({ envelope, canAssign, onClose }: Props) {
  const { budgetId, month } = useBudget();
  const { query, save, assigned, note } = useAllocations({ done: `${envelope.subCategory} saved`, onDone: onClose });
  const [amount, setAmount] = useState<Typed>();
  const [description, setDescription] = useState<string>();
  const parts: [string, number][] = [['Carried in', envelope.carriedIn], ['Assigned', envelope.assigned], ['Spent', -envelope.spent], ['Available', envelope.available]];

  return (
    <FormModal
      opened
      title={envelope.subCategory}
      submit="Save"
      busy={save.isPending}
      error={save.error}
      readOnly={!canAssign}
      onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate([{ subCategoryId: envelope.subCategoryId, amount: amount === undefined ? assigned(envelope.subCategoryId) : (typedNumber(amount) ?? 0), description }]);
      }}
    >
      <table className="table">
        <caption className="visually-hidden">Balance in {formatMonth(month)}</caption>
        <tbody>
          {parts.map(([label, value]) => (
            <tr key={label}>
              <th scope="row">{label}</th>
              <td className={value < 0 && label === 'Available' ? 'number danger' : 'number'}>{formatMoney(value)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <Button
        variant="default"
        leftSection={<ReceiptIcon size={18} aria-hidden />}
        style={{ alignSelf: 'start' }}
        renderRoot={(props) => <Link {...props} to="/budgets/$budgetId/bills" params={{ budgetId: String(budgetId) }} search={{ month: monthKey(month), subCategoryId: envelope.subCategoryId }} />}
      >
        See its bills
      </Button>
      <Loaded query={query} height={60}>
        {() => (
          <>
            <MoneyInput label={`Assigned in ${formatMonth(month)}`} value={amount ?? assigned(envelope.subCategoryId)} onChange={setAmount} />
            <TextInput label="Note" value={description ?? note(envelope.subCategoryId)} onChange={(event) => setDescription(event.currentTarget.value)} />
          </>
        )}
      </Loaded>
    </FormModal>
  );
}
