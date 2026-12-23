import { EnvelopeSimpleIcon, SquaresFourIcon } from '@phosphor-icons/react';
import { createElement, type CSSProperties } from 'react';
import { ENVELOPE_COLORS } from '../theme/palettes';
import { findIcon } from './icons';

/** The colours of a category by its position in the tree. */
export const envelopeColors = (position: number) =>
  ({ '--ground': `var(--envelope-${position % ENVELOPE_COLORS})`, '--flap': `var(--flap-${position % ENVELOPE_COLORS})` }) as CSSProperties;

/** A category's or subcategory's icon, or a neutral one when it has none. Always next to its name, so screen readers skip it. */
export function CategoryIcon({ icon, of = 'subcategory', size = 22 }: { icon: string | null | undefined; of?: 'category' | 'subcategory'; size?: number }) {
  const drawn = findIcon(icon) ?? (of === 'category' ? SquaresFourIcon : EnvelopeSimpleIcon);
  return createElement(drawn, { size, weight: 'duotone', 'aria-hidden': true });
}

export function Picture({ icon, of, position }: { icon: string | null | undefined; of?: 'category' | 'subcategory'; position: number }) {
  return (
    <span className="picture" style={envelopeColors(position)}>
      <CategoryIcon icon={icon} of={of} />
    </span>
  );
}
