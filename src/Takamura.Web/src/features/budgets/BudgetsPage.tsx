import { ActionIcon, Button, NumberInput, Select, Switch, TextInput } from '@mantine/core';
import { PencilSimpleIcon, PlusIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { Link, useNavigate } from '@tanstack/react-router';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { openBudget } from '../../app/open-budget';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { typedNumber, type Typed } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';
import { Empty, Loaded, Page } from '../../ui/Page';
import { envelopeColors } from '../../ui/Picture';

type Budget = Schemas['BudgetSummary'];

export function BudgetsPage() {
  const [withArchived, setWithArchived] = useState(false);
  const [open, setOpen] = useState<'new' | Budget | null>(null);
  const budgets = useQuery(queries.budgets(withArchived));
  return (
    <Page title="Your budgets" lead="Give every dollar of the month a job.">
      <div className="row between">
        <Button leftSection={<PlusIcon weight="bold" aria-hidden />} onClick={() => setOpen('new')}>New budget</Button>
        <Switch label="Show archived" checked={withArchived} onChange={(event) => setWithArchived(event.currentTarget.checked)} />
      </div>
      <Loaded query={budgets}>
        {(list) =>
          list.length === 0 ? (
            <Empty title="No budgets yet"><p>Create one, or open the invitation link someone sent you.</p></Empty>
          ) : (
            <ul className="envelopes">
              {list.map((budget, index) => (
                <li key={budget.id} style={{ position: 'relative' }}>
                  <Link {...openBudget(budget.id)} className="envelope" style={{ ...envelopeColors(index), textDecoration: 'none' }}>
                    <svg className="flap" viewBox="0 0 100 20" preserveAspectRatio="none" aria-hidden><path d="M0 0h100L54 18.5q-4 2.5-8 0z" /></svg>
                    <span className="amount" style={{ overflowWrap: 'anywhere', paddingRight: budget.role === 'Owner' ? 36 : 0 }}>{budget.title}</span>
                    <span className="soft">{budget.role === 'Owner' ? 'Yours' : `${budget.role}, from ${budget.ownerDisplayName}`}{budget.archived && ' · Archived'}</span>
                  </Link>
                  {budget.role === 'Owner' && (
                    <ActionIcon aria-label={`Edit ${budget.title}`} style={{ position: 'absolute', right: 6, bottom: 6 }} onClick={() => setOpen(budget)}><PencilSimpleIcon size={20} /></ActionIcon>
                  )}
                </li>
              ))}
            </ul>
          )
        }
      </Loaded>
      {open === 'new' && <NewBudgetForm budgets={budgets.data ?? []} onClose={() => setOpen(null)} />}
      {open && open !== 'new' && <EditBudgetForm budget={open} onClose={() => setOpen(null)} />}
    </Page>
  );
}

function NewBudgetForm({ budgets, onClose }: { budgets: Budget[]; onClose: () => void }) {
  const navigate = useNavigate();
  const [title, setTitle] = useState('');
  const [copyFrom, setCopyFrom] = useState<string | null>(null);
  const create = useWrite(
    () => read(api.POST('/api/budgets', { body: { title, copyCategoriesFromBudgetId: copyFrom === null ? null : Number(copyFrom) } })),
    { done: 'Budget created', quiet: true, onDone: ({ id }) => void navigate({ to: '/budgets/$budgetId/categories', params: { budgetId: String(id) } }) },
  );
  return (
    <FormModal
      opened size="md" title="New budget" submit="Create" busy={create.isPending} error={create.error} onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        create.mutate(undefined);
      }}
    >
      <TextInput label="Title" value={title} onChange={(event) => setTitle(event.currentTarget.value)} data-autofocus />
      {budgets.length > 0 && <Select label="Copy categories from" placeholder="Start empty" clearable data={budgets.map((budget) => ({ value: String(budget.id), label: budget.title }))} value={copyFrom} onChange={setCopyFrom} />}
    </FormModal>
  );
}

function EditBudgetForm({ budget, onClose }: { budget: Budget; onClose: () => void }) {
  const [title, setTitle] = useState(budget.title);
  const [range, setRange] = useState<Typed>(budget.healthyRangePercent);
  const [archived, setArchived] = useState(budget.archived);
  const params = { path: { budgetId: budget.id }, header: ifMatch(budget.rowVersion) };
  const save = useWrite(() => read(api.PATCH('/api/budgets/{budgetId}', { params, body: { title, archived, healthyRangePercent: typedNumber(range) } })), { done: 'Budget saved', onDone: onClose, quiet: true });
  const remove = useWrite(() => read(api.DELETE('/api/budgets/{budgetId}', { params })), { done: 'Budget deleted', onDone: onClose, quiet: true });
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
