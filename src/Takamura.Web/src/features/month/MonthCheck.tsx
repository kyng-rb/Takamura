import { CheckCircleIcon, WarningCircleIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { queries } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoney } from '../../lib/money';
import { Loaded } from '../../ui/Page';

/** The month's health checks: what needs attention first, then what is fine. */
export function MonthCheck() {
  const { budgetId, month } = useBudget();
  const query = useQuery(queries.health(budgetId, month));
  return (
    <section aria-label="Month check" className="stack">
      <h2 className="section-title">Month check</h2>
      <Loaded query={query}>
        {(health) => (
          <ul className="panel stack">
            {health.checks.toSorted((a, b) => Number(a.ok) - Number(b.ok)).map((check) => (
              <li key={check.code} className="row" style={{ alignItems: 'flex-start', flexWrap: 'nowrap' }}>
                {check.ok ? <CheckCircleIcon size={24} aria-label="Fine" /> : <WarningCircleIcon size={24} weight="fill" className="danger" aria-label="Needs attention" />}
                <div className="grow">
                  <span style={{ fontWeight: check.ok ? 400 : 600 }}>{check.detail}</span>
                  {!check.ok && check.items.length > 0 && (
                    <p className="muted small">{check.items.map((item) => (item.amount === null ? item.name : `${item.name} ${formatMoney(item.amount)}`)).join(', ')}</p>
                  )}
                </div>
              </li>
            ))}
          </ul>
        )}
      </Loaded>
    </section>
  );
}
