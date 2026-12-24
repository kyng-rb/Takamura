import { Tooltip } from '@mantine/core';
import type { Schemas } from '../../api/client';
import { formatMoney } from '../../lib/money';
import { formatMonth, parseMonth } from '../../lib/month';
import classes from './Reports.module.css';

/** One bar a month for what was spent: green up to what was assigned, red past it, with a line between them. The table under it has every figure, so screen readers skip this. */
export function SpendingChart({ totals }: { totals: Schemas['SpendingTotals'][] }) {
  const top = Math.max(1, ...totals.flatMap((total) => [total.spent, total.assigned]));
  const height = (amount: number) => `${(Math.max(0, amount) / top) * 100}%`;
  return (
    <figure className={classes.figure} aria-hidden>
      <figcaption className="row small">
        <span className={classes.key}><i className={classes.within} /> Spent within assigned</span>
        <span className={classes.key}><i className={classes.over} /> Spent over assigned</span>
        <span className={classes.key}><i className={classes.assignedKey} /> Assigned</span>
      </figcaption>
      <div className={classes.chart}>
        {totals.map((total) => {
          const month = parseMonth(total.month)!;
          const over = Math.max(0, total.spent - Math.max(0, total.assigned));
          return (
            <Tooltip key={total.month} multiline label={<>{formatMonth(month)}<br />Spent {formatMoney(total.spent)}<br />Assigned {formatMoney(total.assigned)}{over > 0 && <><br />Over by {formatMoney(over)}</>}</>}>
              <div className={classes.month}>
                <div className={classes.plot}>
                  <div className={classes.bar} style={{ height: height(total.spent) }}>
                    {over > 0 && <span className={classes.over} style={{ flexGrow: over }} />}
                    {total.spent > over && <span className={classes.within} style={{ flexGrow: total.spent - over }} />}
                  </div>
                  {total.assigned > 0 && <span className={classes.assigned} style={{ bottom: height(total.assigned) }} />}
                </div>
                <span className="muted small">{formatMonth(month, 'short').split(' ')[0]}</span>
              </div>
            </Tooltip>
          );
        })}
      </div>
    </figure>
  );
}
