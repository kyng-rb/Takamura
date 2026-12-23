import { ActionIcon, Button, Popover } from '@mantine/core';
import { CaretDownIcon, CaretLeftIcon, CaretRightIcon } from '@phosphor-icons/react';
import { useState } from 'react';
import { formatMonth, monthKey, type YearMonth } from '../lib/month';

type Props = { value: YearMonth; onChange: (month: YearMonth) => void; label: string; variant?: string };

/** A month and its year, chosen from a year's twelve. */
export function MonthPicker({ value, onChange, label, variant = 'default' }: Props) {
  const [opened, setOpened] = useState(false);
  const [year, setYear] = useState(value.year);
  return (
    <Popover opened={opened} onChange={setOpened} width={300} shadow="md" trapFocus returnFocus>
      <Popover.Target>
        <Button
          type="button"
          variant={variant}
          aria-label={`${label}: ${formatMonth(value)}`}
          rightSection={<CaretDownIcon aria-hidden />}
          onClick={() => {
            setYear(value.year);
            setOpened((open) => !open);
          }}
        >
          {formatMonth(value)}
        </Button>
      </Popover.Target>
      <Popover.Dropdown aria-label={label}>
        <div className="row between">
          <ActionIcon aria-label="Previous year" onClick={() => setYear(year - 1)} disabled={year <= 2000}><CaretLeftIcon /></ActionIcon>
          <strong aria-live="polite">{year}</strong>
          <ActionIcon aria-label="Next year" onClick={() => setYear(year + 1)} disabled={year >= 2100}><CaretRightIcon /></ActionIcon>
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: 6 }}>
          {Array.from({ length: 12 }, (_, index) => ({ year, month: index + 1 })).map((month) => {
            const chosen = monthKey(month) === monthKey(value);
            return (
              <Button
                key={month.month}
                type="button"
                variant={chosen ? 'solid' : 'subtle'}
                aria-pressed={chosen}
                aria-label={formatMonth(month)}
                px={0}
                onClick={() => {
                  onChange(month);
                  setOpened(false);
                }}
              >
                {formatMonth(month, 'short').split(' ')[0]}
              </Button>
            );
          })}
        </div>
      </Popover.Dropdown>
    </Popover>
  );
}
