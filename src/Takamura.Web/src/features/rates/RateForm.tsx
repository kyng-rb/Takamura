import { NumberInput } from '@mantine/core';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { useWrite } from '../../api/queries';
import { currentMonth, today } from '../../lib/month';
import { DateInput, typedNumber, type Typed } from '../../ui/fields';
import { FormModal } from '../../ui/FormModal';

type Rate = Schemas['ExchangeRateItem'];

/** Records the rate of a day, or replaces the one stored (UC-007). Replacing needs the version read, so a day already on the page uses its own. Next year's are announced ahead. */
export function RateForm({ rate, known, onClose }: { rate?: Rate; known: Rate[]; onClose: () => void }) {
  const [draft, setDraft] = useState<{ date: string; rate: Typed }>({ date: rate?.date ?? today(), rate: rate?.rate ?? '' });
  const stored = known.find((one) => one.date === draft.date) ?? rate;
  const save = useWrite(
    () => read(api.PUT('/api/exchange-rates/{date}', { params: { path: { date: draft.date }, header: ifMatch(stored?.rowVersion) }, body: { rate: typedNumber(draft.rate) } })),
    { done: 'Rate saved', onDone: onClose, quiet: true },
  );
  return (
    <FormModal
      opened size="md" title={rate ? 'Edit rate' : 'Record a rate'} submit="Save rate" busy={save.isPending} error={save.error} onClose={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
    >
      <DateInput label="Date" value={draft.date} max={`${currentMonth().year + 1}-12-31`} disabled={rate !== undefined} onChange={(event) => setDraft({ ...draft, date: event.currentTarget.value })} />
      <NumberInput
        label="Córdobas per dollar" description="Up to 4 decimals." prefix="C$" decimalScale={4} allowNegative={false} inputMode="decimal"
        value={draft.rate} onChange={(value) => setDraft({ ...draft, rate: value })} data-autofocus
      />
    </FormModal>
  );
}
