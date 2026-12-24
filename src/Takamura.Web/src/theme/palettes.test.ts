import { describe, expect, it } from 'vitest';
import { ENVELOPE_COLORS, palettes, resolvePalette, type Palette } from './palettes';

function luminance(hex: string) {
  const [r, g, b] = [1, 3, 5].map((at) => {
    const channel = parseInt(hex.slice(at, at + 2), 16) / 255;
    return channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4;
  }) as [number, number, number];
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

function contrast(a: string, b: string) {
  const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x) as [number, number];
  return (light + 0.05) / (dark + 0.05);
}

/** Every text and ground that meet on a screen. */
function textPairs({ colors: c, envelopes }: Palette): [string, string, string][] {
  return [
    ['ink on ground', c.ink, c.bg],
    ['ink on panel', c.ink, c.surface],
    ['muted on ground', c.muted, c.bg],
    ['muted on panel', c.muted, c.surface],
    ['danger on ground', c.danger, c.bg],
    ['danger on panel', c.danger, c.surface],
    ['ink on danger ground', c.ink, c.dangerBg],
    ['danger on danger ground', c.danger, c.dangerBg],
    ['badge', c.onDanger, c.danger],
    ['header', c.onHeader, c.header],
    ['muted header', c.onHeaderMuted, c.header],
    ['main action', c.onAccent, c.accent],
    ['solid action', c.bg, c.ink],
    ...envelopes.flatMap(([ground], index): [string, string, string][] => [
      [`ink on envelope ${index}`, c.ink, ground],
      [`soft ink on envelope ${index}`, c.envelopeMuted, ground],
      [`danger on envelope ${index}`, c.danger, ground],
    ]),
  ];
}

describe.each(palettes.map((palette) => [palette.name, palette] as const))('%s', (_, palette) => {
  it('keeps every text at WCAG AA contrast', () => {
    const failing = textPairs(palette).filter(([, text, ground]) => contrast(text, ground) < 4.5).map(([pair, text, ground]) => `${pair}: ${contrast(text, ground).toFixed(2)}`);
    expect(failing).toEqual([]);
  });

  it('keeps field borders at 3:1', () => {
    expect(contrast(palette.colors.border, palette.colors.bg)).toBeGreaterThanOrEqual(3);
  });

  it('keeps chart fills at 3:1', () => {
    const { good, bad, onTarget, bg } = palette.colors;
    expect(contrast(good, bg)).toBeGreaterThanOrEqual(3);
    expect(contrast(bad, bg)).toBeGreaterThanOrEqual(3);
    expect(contrast(onTarget, bg)).toBeGreaterThanOrEqual(3);
  });

  it('has a color for every category position', () => {
    expect(palette.envelopes).toHaveLength(ENVELOPE_COLORS);
  });
});

describe('resolvePalette', () => {
  it('follows the device when asked to', () => {
    expect(resolvePalette('system', false).id).toBe('cobalt');
    expect(resolvePalette('system', true).id).toBe('midnight');
  });

  it('uses the chosen palette whatever the device says', () => {
    expect(resolvePalette('pine', false).id).toBe('pine');
  });

  it('falls back to the device for a palette that no longer exists', () => {
    expect(resolvePalette('gone', true).id).toBe('midnight');
  });
});
