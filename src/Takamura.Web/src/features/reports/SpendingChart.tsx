import { Tooltip } from '@mantine/core';
import { formatMoney } from '../../lib/money';
import classes from './Reports.module.css';
import { partsOf, toneOf, verdictOf, type Spending } from './tones';

export type SpendingBar = { key: string | number; label: string; title: string } & Spending;

type Props = {
  bars: SpendingBar[];
  /** The budget's healthy range, in percent. */
  range: number;
  /** What the line stands for. */
  line?: string;
  /** A table next to it has every figure, so screen readers skip it. */
  decorative?: boolean;
  /** The whole screen for it: names and amounts under each bar, and all the height left. Narrow screens scroll sideways. */
  wide?: boolean;
};

/** Bars of what was spent against a line at what was assigned, in the colors of DEC-025. */
export function SpendingChart({ bars, range, line = 'Assigned', decorative, wide }: Props) {
  const top = Math.max(1, ...bars.flatMap((bar) => [bar.spent, bar.assigned]));
  const height = (amount: number) => `${(Math.max(0, amount) / top) * 100}%`;
  return (
    <figure className={wide ? `${classes.figure} fill` : classes.figure} aria-hidden={decorative}>
      <figcaption className="row small">
        <span className={classes.key}><i className={classes.good} /> Going well</span>
        <span className={classes.key}><i className={classes.onTarget} /> On target{range > 0 && ` (within ${range}%)`}</span>
        <span className={classes.key}><i className={classes.bad} /> Needs attention</span>
        <span className={classes.key}><i className={classes.assignedKey} /> {line}</span>
      </figcaption>
      <div className={wide ? `${classes.scroll} fill` : undefined} {...(wide && { tabIndex: 0, role: 'region', 'aria-label': 'Spending chart' })}>
        <div className={classes.chart}>
          {bars.map((bar) => {
            const { key, label, title, spent, assigned } = bar;
            const verdict = verdictOf(bar, range);
            const tone = toneOf(bar, range);
            const figures = [title, `Spent ${formatMoney(spent)}`, `${line} ${formatMoney(assigned)}`, ...(verdict ? [verdict] : [])];
            return (
              <Tooltip key={key} multiline events={{ hover: true, focus: true, touch: true }} label={figures.map((text) => <div key={text}>{text}</div>)}>
                <div className={classes.column} role="img" aria-label={figures.join(', ')}>
                  <div className={classes.plot}>
                    <div className={classes.bar} style={{ height: height(spent) }}>
                      {partsOf(bar, range).map(({ tone, amount }) => <span key={tone} className={classes[tone]} style={{ flexGrow: amount }} />)}
                    </div>
                    {assigned > 0 && <span className={classes.assigned} style={{ bottom: height(assigned) }} />}
                  </div>
                  <span className={wide ? classes.name : 'muted small'}>{label}</span>
                  {/* The dot shows the color of bars too short to see. */}
                  {wide && <span className={classes.key}>{tone && <i className={classes[tone]} />}{formatMoney(spent)}</span>}
                  {wide && <span className="muted small">of {formatMoney(assigned)}</span>}
                </div>
              </Tooltip>
            );
          })}
        </div>
      </div>
    </figure>
  );
}
