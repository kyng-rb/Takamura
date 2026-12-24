import { NumberInput, Switch, TextInput } from '@mantine/core';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { useWrite } from '../../api/queries';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { typedNumber, type Typed } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';

/** What the owner can change of a budget (UC-015). `onDeleted` is for a screen that can't outlive it. */
export function EditBudgetForm({ budget, onClose, onDeleted = onClose }: { budget: Schemas['BudgetSummary']; onClose: () => void; onDeleted?: () => void }) {
  const [title, setTitle] = useState(budget.title);
  const [range, setRange] = useState<Typed>(budget.healthyRangePercent);
  const [archived, setArchived] = useState(budget.archived);
  const params = { path: { budgetId: budget.id }, header: ifMatch(budget.rowVersion) };
  const save = useWrite(() => read(api.PATCH('/api/budgets/{budgetId}', { params, body: { title, archived, healthyRangePercent: typedNumber(range) } })), { done: 'Budget saved', onDone: onClose, quiet: true });
  const remove = useWrite(() => read(api.DELETE('/api/budgets/{budgetId}', { params })), { done: 'Budget deleted', onDone: onDeleted, quiet: true });
  return (
    <FormModal
      opened size="md" title={`Edit ${budget.title}`} submit="Save" busy={save.isPending || remove.isPending} error={save.error ?? remove.error} onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
      extra={
        <ConfirmButton title={`Delete ${budget.title}?`} body="The budget is deleted for all its members. This can't be undone." confirm="Delete budget" onConfirm={() => remove.mutate(undefined)}>Delete</ConfirmButton>
      }
    >
      <TextInput label="Title" value={title} onChange={(event) => setTitle(event.currentTarget.value)} data-autofocus />
      <NumberInput label="Healthy range" description="How far from what was assigned spending can land, over or under, and still show as on target." suffix="%" allowDecimal={false} value={range} onChange={setRange} />
      <Switch label="Archived" description="Everyone can still read it, and nobody can change it." checked={archived} onChange={(event) => setArchived(event.currentTarget.checked)} />
    </FormModal>
  );
}
