import { NumberInput, Select, TextInput, type NumberInputProps, type SelectProps, type TextInputProps } from '@mantine/core';
import { useMemo } from 'react';
import type { Schemas } from '../api/client';
import type { Currency } from '../lib/money';
import { currencySign } from '../lib/money';
import { CategoryIcon } from './Picture';

/** What a number field holds while someone types: a number, or text like "" or "12.". */
export type Typed = number | string;

/** The number typed, or null when there is none. */
export const typedNumber = (value: Typed) => (value === '' || value === '-' || Number.isNaN(Number(value)) ? null : Number(value));

export function MoneyInput({ currency = 'USD', ...props }: NumberInputProps & { currency?: Currency }) {
  return <NumberInput prefix={currencySign(currency)} decimalScale={2} thousandSeparator="," inputMode="decimal" allowNegative={false} {...props} />;
}

export const DateInput = (props: TextInputProps) => <TextInput type="date" {...props} />;

type EnvelopeSelectProps = Omit<SelectProps, 'data' | 'value' | 'onChange'> & {
  tree: Schemas['CategoryNode'][];
  value: number | null;
  onChange: (subCategoryId: number | null) => void;
  /** Leaves out what can't be chosen here. Archived ones only stay when already chosen. */
  only?: (subCategory: Schemas['SubCategoryNode']) => boolean;
};

/** Chooses a subcategory, grouped by category and with its icon. Typing looks for it. */
export function EnvelopeSelect({ tree, value, onChange, only = () => true, ...props }: EnvelopeSelectProps) {
  const { groups, icons } = useMemo(() => {
    const offered = (category: Schemas['CategoryNode']) => category.subCategories.filter((sub) => sub.id === value || (!sub.archived && !category.archived && only(sub)));
    return {
      groups: tree.map((category) => ({ group: category.description, items: offered(category).map((sub) => ({ value: String(sub.id), label: sub.description })) })).filter((group) => group.items.length > 0),
      icons: new Map(tree.flatMap((category) => category.subCategories.map((sub) => [String(sub.id), sub.icon]))),
    };
  }, [tree, value, only]);
  return (
    <Select
      data={groups}
      value={value === null ? null : String(value)}
      onChange={(id) => onChange(id === null ? null : Number(id))}
      searchable
      placeholder="Choose a subcategory"
      nothingFoundMessage="No subcategory matches"
      leftSection={value !== null && <CategoryIcon icon={icons.get(String(value))} size={20} />}
      renderOption={({ option }) => (
        <span className="row" style={{ gap: 10 }}>
          <CategoryIcon icon={icons.get(option.value)} size={20} />
          {option.label}
        </span>
      )}
      {...props}
    />
  );
}
