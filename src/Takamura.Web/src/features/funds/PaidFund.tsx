import { Button, Modal } from '@mantine/core';
import { useNavigate } from '@tanstack/react-router';
import type { Schemas } from '../../api/client';
import { formatMoney } from '../../lib/money';
import { formatMonth, monthKey, shiftMonth } from '../../lib/month';
import { targetOf } from './target';

/** A cycle already paid is history (UC-037): it can't change, so this leads to the month where the next target starts. */
export function PaidFund({ fund, onClose }: { fund: Schemas['SinkingFundMonth']; onClose: () => void }) {
  const navigate = useNavigate();
  const { amount, due, paid, recurrence } = targetOf(fund)!;
  const next = shiftMonth(paid!, 1);
  return (
    <Modal opened onClose={onClose} title={<strong>{fund.subCategory} was paid</strong>} closeButtonProps={{ 'aria-label': 'Close' }}>
      <div className="stack">
        <p>
          The {formatMoney(amount)} due in {formatMonth(due)} was marked as paid in {formatMonth(paid!)}, so this target can't change any more.{' '}
          {recurrence === 'Yearly' ? `The next one starts in ${formatMonth(next)}: go there to change its amount or its due month.` : `To save for it again, set a new target in ${formatMonth(next)}.`}
        </p>
        <div className="row" style={{ justifyContent: 'flex-end' }}>
          <Button variant="default" onClick={onClose}>Close</Button>
          <Button
            onClick={() => {
              onClose();
              void navigate({ to: '.', search: (previous) => ({ ...previous, month: monthKey(next) }) });
            }}
          >
            Go to {formatMonth(next)}
          </Button>
        </div>
      </div>
    </Modal>
  );
}
