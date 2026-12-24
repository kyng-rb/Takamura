import { Tooltip } from '@mantine/core';
import { formatMoney } from '../../lib/money';
import classes from './Reports.module.css';

export type SpendingBar = { key: string | number; label: string; title: string; spent: number; assigned: number };

type Props = {
  bars: SpendingBar[];
  /** What the line stands for. */
  line?: string;
  /** A table next to it has every figure, so screen readers skip it. */
  decorative?: boolean;
  /** Room for names, with each amount under its own; narrow screens scroll sideways. */
  wide?: boolean;
};

/** Bars of what was spent: green up to what was assigned, red past it, with a line between them. */
export function SpendingChart({ bars, line = 'Assigned', decorative, wide }: Props) {
  const top = Math.max(1, ...bars.flatMap((bar) => [bar.spent, bar.assigned]));
  const height = (amount: number) => `${(Math.max(0, amount) / top) * 100}%`;
  return (
    <figure className={classes.figure} aria-hidden={decorative}>
      <figcaption className="row small">
        <span className={classes.key}><i className={classes.within} /> Spent within assigned</span>
        <span className={classes.key}><i className={classes.over} /> Spent over assigned</span>
        <span className={classes.key}><i className={classes.assignedKey} /> {line}</span>
      </figcaption>
      <div className={wide ? classes.scroll : undefined} {...(wide && { tabIndex: 0, role: 'region', 'aria-label': 'Spending chart' })}>
        <div className={classes.chart}>
          {bars.map(({ key, label, title, spent, assigned }) => {
            const over = Math.max(0, spent - Math.max(0, assigned));
            const figures = [title, `Spent ${formatMoney(spent)}`, `${line} ${formatMoney(assigned)}`, ...(over > 0 ? [`Over by ${formatMoney(over)}`] : [])];
            return (
              <Tooltip key={key} multiline events={{ hover: true, focus: true, touch: true }} label={figures.map((text) => <div key={text}>{text}</div>)}>
                <div className={classes.column} role="img" aria-label={figures.join(', ')}>
                  <div className={classes.plot}>
                    <div className={classes.bar} style={{ height: height(spent) }}>
                      {over > 0 && <span className={classes.over} style={{ flexGrow: over }} />}
                      {spent > over && <span className={classes.within} style={{ flexGrow: spent - over }} />}
                    </div>
                    {assigned > 0 && <span className={classes.assigned} style={{ bottom: height(assigned) }} />}
                  </div>
                  <span className="muted small">{label}</span>
                  {wide && <span className="small">{formatMoney(spent)}</span>}
                </div>
              </Tooltip>
            );
          })}
        </div>
      </div>
    </figure>
  );
}
