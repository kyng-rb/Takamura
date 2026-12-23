import { createTheme, defaultVariantColorsResolver, MantineProvider, type MantineColorsTuple, type VariantColorsResolver } from '@mantine/core';
import { useLocalStorage, useMediaQuery } from '@mantine/hooks';
import { createContext, useContext, useLayoutEffect, useMemo, type ReactNode } from 'react';
import { resolvePalette, SYSTEM, type Palette } from './palettes';

const kebab = (name: string) => name.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`);

/** The palette as CSS variables: ours, and the few Mantine reads for its own surfaces. */
function cssVariables({ colors, envelopes }: Palette): Record<string, string> {
  return {
    ...Object.fromEntries(Object.entries(colors).map(([name, value]) => [`--${kebab(name)}`, value])),
    ...Object.fromEntries(envelopes.flatMap(([ground, flap], index) => [[`--envelope-${index}`, ground], [`--flap-${index}`, flap]])),
    '--mantine-color-body': colors.bg,
    '--mantine-color-text': colors.ink,
    '--mantine-color-dimmed': colors.muted,
    '--mantine-color-placeholder': colors.muted,
    '--mantine-color-default': colors.bg,
    '--mantine-color-default-hover': colors.surface,
    '--mantine-color-default-color': colors.ink,
    '--mantine-color-default-border': colors.border,
    '--mantine-color-error': colors.danger,
    '--mantine-color-anchor': colors.ink,
  };
}

/** Buttons: "filled" is the one main action, "solid" a strong second, "default" outlined, "danger" for what can't be undone. */
const variantColorResolver: VariantColorsResolver = (input) => {
  const look = (background: string, color: string, border = 'transparent') => ({ background, hover: `color-mix(in srgb, ${background}, var(--ink) 9%)`, color, border: `1.5px solid ${border}` });
  switch (input.variant) {
    case 'filled': return look('var(--accent)', 'var(--on-accent)');
    case 'solid': return { ...look('var(--ink)', 'var(--bg)'), hover: 'color-mix(in srgb, var(--ink), var(--bg) 16%)' };
    case 'danger': return look('var(--danger)', 'var(--on-danger)');
    case 'default': return { ...look('transparent', 'var(--ink)', 'var(--border)'), hover: 'var(--surface)' };
    case 'subtle': return { ...look('transparent', 'currentColor'), hover: 'color-mix(in srgb, currentColor 12%, transparent)' };
    default: return defaultVariantColorsResolver(input);
  }
};

const base = createTheme({
  fontFamily: "'Figtree Variable', 'Avenir Next', system-ui, sans-serif",
  headings: { fontFamily: 'inherit', fontWeight: '700' },
  defaultRadius: 'md',
  radius: { md: '12px', lg: '16px' },
  cursorType: 'pointer',
  autoContrast: true,
  variantColorResolver,
  components: {
    Button: { defaultProps: { radius: 'xl', size: 'md', variant: 'filled' } },
    ActionIcon: { defaultProps: { radius: 'xl', size: 44, variant: 'subtle' } },
    TextInput: { defaultProps: { size: 'md' } },
    NumberInput: { defaultProps: { size: 'md', hideControls: true } },
    Select: { defaultProps: { size: 'md' } },
    Autocomplete: { defaultProps: { size: 'md' } },
    Modal: { defaultProps: { radius: 'lg', centered: true, overlayProps: { backgroundOpacity: 0.5 } } },
  },
});

const all = (color: string) => Array(10).fill(color) as unknown as MantineColorsTuple;

/** Mantine paints fields, switches and tabs with its own grays: these are the palette's instead, in the order it uses them. */
const themeOf = ({ colors: c, scheme }: Palette) =>
  createTheme({
    ...base,
    primaryColor: 'ink',
    colors: {
      ink: all(c.ink),
      gray: [c.surface, c.surface, c.surface, c.border, c.border, c.muted, c.muted, c.ink, c.ink, c.ink],
      dark: [c.ink, c.ink, c.muted, c.muted, c.border, c.line, c.surface, c.bg, c.surface, c.bg],
    },
    black: c.ink,
    // In dark palettes the "white" parts lie on fields; the light ones are the page's own ground.
    white: scheme === 'dark' ? '#ffffff' : c.bg,
  });

type ThemeChoice = { choice: string; palette: Palette; choose: (id: string) => void };
const ThemeContext = createContext<ThemeChoice | null>(null);

export function useThemeChoice() {
  const value = useContext(ThemeContext);
  if (!value) throw new Error('useThemeChoice needs a ThemeProvider');
  return value;
}

/** The color profile of this device: kept in the browser, applied before the first paint. */
export function ThemeProvider({ children }: { children: ReactNode }) {
  const [choice, choose] = useLocalStorage({ key: 'takamura-palette', defaultValue: SYSTEM, getInitialValueInEffect: false });
  const deviceIsDark = useMediaQuery('(prefers-color-scheme: dark)', undefined, { getInitialValueInEffect: false }) ?? false;
  const palette = resolvePalette(choice, deviceIsDark);

  useLayoutEffect(() => {
    const root = document.documentElement;
    root.dataset.palette = palette.id;
    for (const [name, value] of Object.entries(cssVariables(palette))) root.style.setProperty(name, value);
  }, [palette]);

  const theme = useMemo(() => themeOf(palette), [palette]);
  const value = useMemo(() => ({ choice, palette, choose }), [choice, palette, choose]);
  return (
    <ThemeContext value={value}>
      {/* In tests nothing has a size, and Mantine would hide every dropdown for it. */}
      <MantineProvider env={import.meta.env.MODE === 'test' ? 'test' : 'default'} theme={theme} forceColorScheme={palette.scheme}>{children}</MantineProvider>
    </ThemeContext>
  );
}
