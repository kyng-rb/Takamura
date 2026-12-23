import { Radio } from '@mantine/core';
import { useState } from 'react';
import type { Schemas } from '../../api/client';
import { formatMoney, sumMoney } from '../../lib/money';
import { MoneyInput, typedNumber, type Typed } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';
import { Loaded } from '../../ui/Page';
import { useAllocations } from './use-allocations';

const LEFT = 'left';
type Props = { envelope: Schemas['EnvelopeBalance']; others: Schemas['EnvelopeBalance'][]; leftToAssign: number; onClose: () => void };

/** Raises an overspent envelope from what is left to assign, or by lowering another one, in one change. */
export function CoverForm({ envelope, others, leftToAssign, onClose }: Props) {
  const { query, save, assigned } = useAllocations({ done: `${envelope.subCategory} covered`, onDone: onClose });
  // Only this month's money can move: what an envelope brought from before was assigned in other months.
  const sources = others.map((other) => ({ id: String(other.subCategoryId), name: other.subCategory, spare: Math.min(other.available, other.assigned) })).filter((source) => source.spare > 0);
  if (leftToAssign > 0) sources.unshift({ id: LEFT, name: 'Left to assign', spare: leftToAssign });
  const [source, setSource] = useState(sources[0]?.id ?? '');
  const [amount, setAmount] = useState<Typed>(-envelope.available);

  return (
    <FormModal
      opened
      title={`Cover ${envelope.subCategory}`}
      submit="Cover"
      busy={save.isPending}
      error={save.error}
      readOnly={sources.length === 0}
      onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        const moved = typedNumber(amount) ?? 0;
        const raised = { subCategoryId: envelope.subCategoryId, amount: sumMoney([assigned(envelope.subCategoryId), moved]) };
        const lowered = source === LEFT ? [] : [{ subCategoryId: Number(source), amount: sumMoney([assigned(Number(source)), -moved]) }];
        save.mutate([raised, ...lowered]);
      }}
    >
      <p>{envelope.subCategory} is overspent by {formatMoney(-envelope.available)}.</p>
      {sources.length === 0 ? (
        <p>No envelope has money from this month to spare. Raise the month budget from the pool first.</p>
      ) : (
        <Loaded query={query}>
          {() => (
            <>
              <MoneyInput label="Amount" value={amount} onChange={setAmount} fixedDecimalScale />
              <Radio.Group label="Take it from" value={source} onChange={setSource}>
                <div className="stack" style={{ gap: 4, marginTop: 6 }}>
                  {sources.map(({ id, name, spare }) => (
                    <Radio key={id} value={id} label={`${name} · ${formatMoney(spare)}`} styles={{ body: { alignItems: 'center', minHeight: 40 } }} />
                  ))}
                </div>
              </Radio.Group>
            </>
          )}
        </Loaded>
      )}
    </FormModal>
  );
}
