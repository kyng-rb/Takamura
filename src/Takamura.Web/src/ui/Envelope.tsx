import type { ReactNode } from 'react';
import { formatMoney } from '../lib/money';
import { CategoryIcon, envelopeColors } from './Picture';

type Props = {
  name: string;
  icon: string | null | undefined;
  position: number;
  amount: number;
  /** How full it is, 0 to 100. */
  level: number;
  detail: ReactNode;
  badge?: ReactNode;
  onOpen?: () => void;
};

/** A subcategory as an envelope: what is left in it, how full it is and one line about it. */
export function Envelope({ name, icon, position, amount, level, detail, badge, onOpen }: Props) {
  const Box = onOpen ? 'button' : 'div';
  return (
    <Box className="envelope" style={envelopeColors(position)} {...(onOpen && { type: 'button', onClick: onOpen })}>
      <svg className="flap" viewBox="0 0 100 20" preserveAspectRatio="none" aria-hidden>
        <path d="M0 0h100L54 18.5q-4 2.5-8 0z" />
      </svg>
      <span className="name">
        <CategoryIcon icon={icon} />
        {name}
      </span>
      <span className="row between" style={{ gap: 6 }}>
        <span className={amount < 0 ? 'amount danger' : 'amount'}>{formatMoney(amount)}</span>
        {badge}
      </span>
      <span className="level" aria-hidden>
        <span style={{ width: `${Math.min(100, Math.max(0, level))}%` }} />
      </span>
      <span className="soft">{detail}</span>
    </Box>
  );
}
