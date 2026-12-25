import { Button, TextInput } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { queries } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoney, sumMoney } from '../../lib/money';
import { formatMonth } from '../../lib/month';
import { MoneyInput, typedNumber, type Typed } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';
import { Loaded } from '../../ui/Page';
import { Picture } from '../../ui/Picture';
import classes from './AssignForm.module.css';
import { useAllocations } from './use-allocations';

/** Every envelope of the month in one form, with what is left to assign as it is typed (UC-019). */
export function AssignForm({ leftToAssign, onClose }: { leftToAssign: number; onClose: () => void }) {
  const { budgetId, month, tree, envelopes } = useBudget();
  const { query, save, assigned, note } = useAllocations({ done: 'Money assigned', onDone: onClose });
  const funds = useQuery(queries.funds(budgetId, month));
  const suggested = new Map(funds.data?.funds.map((fund) => [fund.subCategoryId, fund.suggestedContribution ?? 0]));
  const [typed, setTyped] = useState<Record<number, Typed>>({});
  const [notes, setNotes] = useState<Record<number, string>>({});

  const amountOf = (id: number) => (typed[id] === undefined ? assigned(id) : (typedNumber(typed[id]) ?? 0));
  const noteOf = (id: number) => notes[id] ?? note(id);
  const changes = [...envelopes.keys()]
    .filter((id) => amountOf(id) !== assigned(id) || noteOf(id) !== note(id))
    .map((id) => ({ subCategoryId: id, amount: amountOf(id), description: notes[id] }));
  const left = sumMoney([leftToAssign, ...changes.map(({ subCategoryId, amount }) => assigned(subCategoryId) - amount)]);
  const type = (id: number, value: Typed) => setTyped((before) => ({ ...before, [id]: value }));

  return (
    <FormModal
      opened
      size="xl"
      title={`Assign ${formatMonth(month)}`}
      submit="Save"
      busy={save.isPending}
      error={save.error}
      onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        if (changes.length === 0) onClose();
        else save.mutate(changes);
      }}
    >
      <p className={classes.left} data-over={left < 0 || undefined} aria-live="polite">
        {left < 0 ? `${formatMoney(-left)} more than the month budget` : `${formatMoney(left)} left to assign`}
      </p>
      <Loaded query={query}>
        {() =>
          tree
            .map((category) => ({ ...category, subCategories: category.subCategories.filter((sub) => !sub.archived) }))
            .filter((category) => category.subCategories.length > 0)
            .map((category) => (
              <section key={category.id} aria-label={category.description}>
                <h2 className="section-title">{category.description}</h2>
                {category.subCategories.map((sub) => {
                  const suggestion = suggested.get(sub.id) ?? 0;
                  const amount = typed[sub.id] ?? assigned(sub.id);
                  return (
                    <div key={sub.id} className={classes.line}>
                      <Picture icon={sub.icon} position={envelopes.get(sub.id)!.position} />
                      <label htmlFor={`assign-${sub.id}`} className="grow">{sub.description}</label>
                      {suggestion > 0 && typedNumber(amount) !== suggestion && (
                        <Button type="button" variant="default" size="sm" aria-label={`Use the suggested ${formatMoney(suggestion)} for ${sub.description}`} onClick={() => type(sub.id, suggestion)}>
                          Use {formatMoney(suggestion)}
                        </Button>
                      )}
                      <TextInput className={classes.note} aria-label={`Note for ${sub.description}`} placeholder="Note" value={noteOf(sub.id)} onChange={(event) => { const { value } = event.currentTarget; setNotes((before) => ({ ...before, [sub.id]: value })); }} />
                      <MoneyInput id={`assign-${sub.id}`} className={classes.amount} value={amount} onChange={(value) => type(sub.id, value)} onFocus={(event) => event.currentTarget.select()} />
                    </div>
                  );
                })}
              </section>
            ))
        }
      </Loaded>
    </FormModal>
  );
}
