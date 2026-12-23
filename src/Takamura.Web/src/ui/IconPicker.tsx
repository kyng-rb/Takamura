import { ActionIcon, Button, Popover, ScrollArea, TextInput, UnstyledButton } from '@mantine/core';
import { CaretDownIcon } from '@phosphor-icons/react';
import { useState } from 'react';
import classes from './IconPicker.module.css';
import { iconGroups, iconName } from './icons';
import { CategoryIcon } from './Picture';

type Props = { value: string | null; onChange: (icon: string | null) => void; label: string; of?: 'category' | 'subcategory' };

/** Chooses the icon of a category or subcategory from the ones this app can draw. */
export function IconPicker({ value, onChange, label, of }: Props) {
  const [opened, setOpened] = useState(false);
  const [search, setSearch] = useState('');
  const wanted = search.trim().toLowerCase();
  const groups = iconGroups
    .map((group) => ({ ...group, icons: Object.entries(group.icons).filter(([key]) => `${iconName(key)} ${group.name.toLowerCase()}`.includes(wanted)) }))
    .filter((group) => group.icons.length > 0);

  const pick = (icon: string | null) => {
    onChange(icon);
    setOpened(false);
    setSearch('');
  };

  return (
    <Popover opened={opened} onChange={setOpened} width={320} position="bottom-start" shadow="md" trapFocus returnFocus>
      <Popover.Target>
        <UnstyledButton type="button" className={classes.target} aria-label={`${label}: ${value ? iconName(value) : 'none'}`} onClick={() => setOpened((open) => !open)}>
          <CategoryIcon icon={value} of={of} size={24} />
          <CaretDownIcon size={14} aria-hidden />
        </UnstyledButton>
      </Popover.Target>
      <Popover.Dropdown aria-label={label}>
        <div className="stack">
          <TextInput aria-label="Search icons" placeholder="Search icons" value={search} onChange={(event) => setSearch(event.currentTarget.value)} data-autofocus />
          <ScrollArea.Autosize mah={280} type="auto">
            {groups.length === 0 && <p className="muted">No icon matches "{search}".</p>}
            {groups.map((group) => (
              <section key={group.name} aria-label={group.name}>
                <h3 className={classes.group}>{group.name}</h3>
                <div className={classes.grid}>
                  {group.icons.map(([key, Icon]) => (
                    <ActionIcon key={key} radius="md" aria-label={iconName(key)} title={iconName(key)} aria-pressed={key === value} variant={key === value ? 'solid' : 'subtle'} onClick={() => pick(key)}>
                      <Icon size={24} weight="duotone" aria-hidden />
                    </ActionIcon>
                  ))}
                </div>
              </section>
            ))}
          </ScrollArea.Autosize>
          {value && (
            <Button variant="default" onClick={() => pick(null)}>
              Remove icon
            </Button>
          )}
        </div>
      </Popover.Dropdown>
    </Popover>
  );
}
