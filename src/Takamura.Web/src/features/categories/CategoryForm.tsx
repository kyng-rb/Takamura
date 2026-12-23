import { ActionIcon, Button, Select, Switch, TextInput } from '@mantine/core';
import { PlusIcon, TrashIcon } from '@phosphor-icons/react';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { FormModal } from '../../ui/FormModal';
import { IconPicker } from '../../ui/IconPicker';
import { typeOptions } from './types';

/** A name and its icon, side by side. */
function NameAndIcon(props: { name: string; icon: string | null; onName: (name: string) => void; onIcon: (icon: string | null) => void; label?: string; iconLabel?: string; of: 'category' | 'subcategory' }) {
  return (
    <div className="row grow" style={{ alignItems: 'flex-end', flexWrap: 'nowrap' }}>
      <IconPicker label={props.iconLabel ?? 'Icon'} value={props.icon} onChange={props.onIcon} of={props.of} />
      <TextInput className="grow" label={props.label ?? 'Name'} value={props.name} onChange={(event) => props.onName(event.currentTarget.value)} />
    </div>
  );
}

const drafted = (key: number) => ({ key, description: '', icon: null as string | null, type: 'Regular' });

export function NewCategoryForm({ onClose }: { onClose: () => void }) {
  const { budgetId } = useBudget();
  const [name, setName] = useState('');
  const [icon, setIcon] = useState<string | null>(null);
  const [rows, setRows] = useState([drafted(1)]);
  const change = (key: number, part: Partial<(typeof rows)[number]>) => setRows((before) => before.map((row) => (row.key === key ? { ...row, ...part } : row)));
  const save = useWrite(
    () =>
      read(
        api.POST('/api/budgets/{budgetId}/categories', {
          params: { path: { budgetId } },
          body: { description: name, icon, subCategories: rows.filter((row) => row.description.trim() !== '').map(({ description, type, icon: picture }) => ({ description, type, icon: picture })) },
        }),
      ),
    { done: 'Category created', onDone: onClose, quiet: true },
  );
  return (
    <FormModal
      opened title="New category" submit="Save" busy={save.isPending} error={save.error} onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
    >
      <NameAndIcon name={name} icon={icon} onName={setName} onIcon={setIcon} of="category" />
      <h2 className="section-title">Subcategories</h2>
      {rows.map((row, index) => (
        <div key={row.key} className="row" style={{ alignItems: 'flex-end' }}>
          <div style={{ flex: '1 1 260px' }}>
            <NameAndIcon
              name={row.description} icon={row.icon} of="subcategory" label={`Subcategory ${index + 1}`} iconLabel={`Icon of subcategory ${index + 1}`}
              onName={(description) => change(row.key, { description })} onIcon={(picture) => change(row.key, { icon: picture })}
            />
          </div>
          <Select style={{ flex: '1 1 130px' }} label={`Type of subcategory ${index + 1}`} data={typeOptions} allowDeselect={false} value={row.type} onChange={(type) => change(row.key, { type: type! })} />
          {rows.length > 1 && <ActionIcon type="button" aria-label={`Remove subcategory ${index + 1}`} onClick={() => setRows(rows.filter((one) => one !== row))}><TrashIcon size={20} /></ActionIcon>}
        </div>
      ))}
      <Button type="button" variant="default" style={{ alignSelf: 'start' }} leftSection={<PlusIcon aria-hidden />} onClick={() => setRows([...rows, drafted(rows.at(-1)!.key + 1)])}>Another subcategory</Button>
    </FormModal>
  );
}

export function EditCategoryForm({ category, onClose }: { category: Schemas['CategoryNode']; onClose: () => void }) {
  const [name, setName] = useState(category.description);
  const [icon, setIcon] = useState(category.icon);
  const [archived, setArchived] = useState(category.archived);
  const params = { path: { categoryId: category.id }, header: ifMatch(category.rowVersion) };
  // Blank takes the icon away; null would keep it (DEC-023).
  const save = useWrite(() => read(api.PATCH('/api/categories/{categoryId}', { params, body: { description: name, icon: icon ?? '', archived } })), { done: 'Category saved', onDone: onClose, quiet: true });
  const remove = useWrite(() => read(api.DELETE('/api/categories/{categoryId}', { params })), { done: 'Category deleted', onDone: onClose, quiet: true });
  return (
    <FormModal
      opened title={`Edit ${category.description}`} submit="Save" busy={save.isPending || remove.isPending} error={save.error ?? remove.error} onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
      extra={
        <ConfirmButton title={`Delete ${category.description}?`} body="It is deleted with all its subcategories. This can't be undone. Categories with records can only be archived." confirm="Delete category" onConfirm={() => remove.mutate(undefined)}>
          Delete
        </ConfirmButton>
      }
    >
      <NameAndIcon name={name} icon={icon} onName={setName} onIcon={setIcon} of="category" />
      <Switch label="Archived" description="Hidden from new bills and assignments, with its subcategories. Its records stay." checked={archived} onChange={(event) => setArchived(event.currentTarget.checked)} />
    </FormModal>
  );
}

/** Adds a subcategory to a category, or edits one. */
export function SubCategoryForm({ category, sub, onClose }: { category: Schemas['CategoryNode']; sub?: Schemas['SubCategoryNode']; onClose: () => void }) {
  const { tree } = useBudget();
  const [name, setName] = useState(sub?.description ?? '');
  const [icon, setIcon] = useState(sub?.icon ?? null);
  const [type, setType] = useState<string>(sub?.type ?? 'Regular');
  const [archived, setArchived] = useState(sub?.archived ?? false);
  const [categoryId, setCategoryId] = useState(category.id);
  const params = { path: { subCategoryId: sub?.id ?? 0 }, header: ifMatch(sub?.rowVersion) };
  const save = useWrite(
    () =>
      sub
        ? read(api.PATCH('/api/subcategories/{subCategoryId}', { params, body: { description: name, icon: icon ?? '', type, archived, categoryId } }))
        : read(api.POST('/api/categories/{categoryId}/subcategories', { params: { path: { categoryId: category.id } }, body: { description: name, icon, type } })),
    { done: 'Subcategory saved', onDone: onClose, quiet: true },
  );
  const remove = useWrite(() => read(api.DELETE('/api/subcategories/{subCategoryId}', { params })), { done: 'Subcategory deleted', onDone: onClose, quiet: true });
  return (
    <FormModal
      opened title={sub ? `Edit ${sub.description}` : `New subcategory in ${category.description}`} submit="Save" busy={save.isPending || remove.isPending} error={save.error ?? remove.error} onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
      extra={
        sub && (
          <ConfirmButton title={`Delete ${sub.description}?`} body="This can't be undone. A subcategory with records can only be archived." confirm="Delete subcategory" onConfirm={() => remove.mutate(undefined)}>
            Delete
          </ConfirmButton>
        )
      }
    >
      <NameAndIcon name={name} icon={icon} onName={setName} onIcon={setIcon} of="subcategory" />
      <div className="form-grid">
        <Select label="Type" data={typeOptions} allowDeselect={false} value={type} onChange={(value) => setType(value!)} />
        {sub && (
          <Select
            label="Category" allowDeselect={false} value={String(categoryId)} onChange={(value) => setCategoryId(Number(value))}
            data={tree.filter((one) => !one.archived || one.id === category.id).map((one) => ({ value: String(one.id), label: one.description }))}
          />
        )}
      </div>
      {sub && <Switch label="Archived" description="Hidden from new bills and assignments. Its records stay." checked={archived} onChange={(event) => setArchived(event.currentTarget.checked)} />}
    </FormModal>
  );
}
