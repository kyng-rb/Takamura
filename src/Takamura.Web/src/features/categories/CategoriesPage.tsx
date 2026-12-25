import { ActionIcon, Button, Switch } from '@mantine/core';
import { ArrowDownIcon, ArrowUpIcon, PencilSimpleIcon, PlusIcon } from '@phosphor-icons/react';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { current } from '../../lib/current';
import { Empty, Page } from '../../ui/Page';
import { Picture } from '../../ui/Picture';
import { EditCategoryForm, NewCategoryForm, SubCategoryForm } from './CategoryForm';
import { typeNames } from './types';

type Category = Schemas['CategoryNode'];
type Open = { form: 'new' } | { form: 'category'; category: Category } | { form: 'sub'; category: Category; sub?: Schemas['SubCategoryNode'] };

/** The budget's categories and subcategories: names, icons, order and archive (UC-009, UC-011). */
export function CategoriesPage() {
  const { budget, tree, canWrite } = useBudget();
  const [open, setOpen] = useState<Open | null>(null);
  const [withArchived, setWithArchived] = useState(false);
  const close = () => setOpen(null);
  const moveCategory = useWrite(({ row, to }: { row: Category; to: number }) =>
    read(api.PATCH('/api/categories/{categoryId}', { params: { path: { categoryId: row.id }, header: ifMatch(row.rowVersion) }, body: { sortOrder: to } })));
  const moveSub = useWrite(({ row, to }: { row: Schemas['SubCategoryNode']; to: number }) =>
    read(api.PATCH('/api/subcategories/{subCategoryId}', { params: { path: { subCategoryId: row.id }, header: ifMatch(row.rowVersion) }, body: { sortOrder: to } })));
  const hasArchived = tree.some((category) => category.archived || category.subCategories.some((sub) => sub.archived));
  const visible = <T extends { archived: boolean }>(rows: T[]) => rows.filter((row) => withArchived || !row.archived);

  return (
    <Page name={`Categories, ${budget.title}`} title="Categories" lead="Each subcategory is an envelope. Give them a name and an icon you recognize at a glance.">
      <div className="row between">
        {canWrite && <Button leftSection={<PlusIcon weight="bold" aria-hidden />} onClick={() => setOpen({ form: 'new' })}>New category</Button>}
        {hasArchived && <Switch label="Show archived" checked={withArchived} onChange={(event) => setWithArchived(event.currentTarget.checked)} />}
      </div>
      {tree.length === 0 && <Empty title="No categories yet"><p>Start with one like Vivienda, and add its subcategories: Hipoteca, Luz, Agua.</p></Empty>}
      <div className="category-columns">
        {visible(tree).map((category) => {
          const position = tree.indexOf(category);
          return (
            <section key={category.id} className="panel" aria-label={category.description}>
              <Row
                name={category.description} heading archived={category.archived} picture={<Picture icon={category.icon} of="category" position={position} />}
                at={position} of={tree.length} editable={canWrite} busy={moveCategory.isPending}
                onMove={(to) => moveCategory.mutate({ row: category, to })} onEdit={() => setOpen({ form: 'category', category })}
              />
              <ul>
                {visible(category.subCategories).map((sub) => (
                  <li key={sub.id}>
                    <Row
                      name={sub.description} note={sub.type === 'Regular' ? undefined : typeNames[sub.type]} archived={sub.archived} picture={<Picture icon={sub.icon} position={position} />}
                      at={category.subCategories.indexOf(sub)} of={category.subCategories.length} editable={canWrite} busy={moveSub.isPending}
                      onMove={(to) => moveSub.mutate({ row: sub, to })} onEdit={() => setOpen({ form: 'sub', category, sub })}
                    />
                  </li>
                ))}
              </ul>
              {canWrite && !category.archived && (
                <Button variant="subtle" leftSection={<PlusIcon aria-hidden />} aria-label={`Add subcategory to ${category.description}`} onClick={() => setOpen({ form: 'sub', category })}>Add subcategory</Button>
              )}
            </section>
          );
        })}
      </div>
      {open?.form === 'new' && <NewCategoryForm onClose={close} />}
      {open?.form === 'category' && <EditCategoryForm category={current(tree, open.category, (one) => one.id)} onClose={close} />}
      {open?.form === 'sub' && <SubCategoryForm category={open.category} sub={open.sub && current(tree.flatMap((category) => category.subCategories), open.sub, (one) => one.id)} onClose={close} />}
    </Page>
  );
}

type RowProps = {
  name: string; note?: string; heading?: boolean; archived: boolean; picture: React.ReactNode;
  /** Its place among its siblings, from 0. */
  at: number; of: number; editable: boolean; busy: boolean; onMove: (to: number) => void; onEdit: () => void;
};

function Row({ name, note, heading, archived, picture, at, of, editable, busy, onMove, onEdit }: RowProps) {
  const Name = heading ? 'h2' : 'span';
  return (
    <div className="row" style={{ flexWrap: 'nowrap', gap: 10, padding: '6px 0' }}>
      {picture}
      <div className="grow" style={{ overflowWrap: 'anywhere' }}>
        <Name className={heading ? 'section-title' : undefined}>{name}</Name>
        {(note || archived) && <p className="muted small">{[note, archived && 'Archived'].filter(Boolean).join(', ')}</p>}
      </div>
      {editable && (
        <div style={{ display: 'flex', flex: 'none' }}>
          <ActionIcon size={40} aria-label={`Move ${name} up`} disabled={at === 0 || busy} onClick={() => onMove(at)}><ArrowUpIcon size={18} /></ActionIcon>
          <ActionIcon size={40} aria-label={`Move ${name} down`} disabled={at === of - 1 || busy} onClick={() => onMove(at + 2)}><ArrowDownIcon size={18} /></ActionIcon>
          <ActionIcon size={40} aria-label={`Edit ${name}`} onClick={onEdit}><PencilSimpleIcon size={18} /></ActionIcon>
        </div>
      )}
    </div>
  );
}
