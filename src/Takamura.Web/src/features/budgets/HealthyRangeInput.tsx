import { NumberInput } from '@mantine/core';
import type { Typed } from '../../ui/fields';

/** What a new budget starts with, like in the API (DEC-025). */
export const defaultHealthyRange = 2;

export function HealthyRangeInput({ value, onChange }: { value: Typed; onChange: (value: Typed) => void }) {
  return <NumberInput label="Healthy range" description="How far from what was assigned spending can land, over or under, and still show as on target." suffix="%" allowDecimal={false} value={value} onChange={onChange} />;
}
