/** Categories take these in order, so neighbours never share one; the ninth starts over. */
export const ENVELOPE_COLORS = 8;

export type PaletteColors = {
  bg: string;
  surface: string;
  ink: string;
  muted: string;
  /** Hairlines between things. */
  line: string;
  /** Edges of fields and buttons. */
  border: string;
  header: string;
  onHeader: string;
  onHeaderMuted: string;
  accent: string;
  onAccent: string;
  danger: string;
  onDanger: string;
  dangerBg: string;
  /** Chart fills: spending that goes well, that doesn't, and that lands on its target (DEC-025). */
  good: string;
  bad: string;
  onTarget: string;
  envelopeMuted: string;
  /** The empty part of a level bar on an envelope. */
  track: string;
};

export type Palette = {
  id: string;
  name: string;
  scheme: 'light' | 'dark';
  colors: PaletteColors;
  /** [ground, flap] of an envelope. */
  envelopes: [string, string][];
};

const pastels: [string, string][] = [
  ['#cfe3ff', '#a9cbfb'],
  ['#ffe39a', '#f8cf62'],
  ['#ffd3bd', '#f9b595'],
  ['#e3d8fa', '#cbb9f2'],
  ['#cdeedb', '#a3dcbc'],
  ['#d5ecee', '#a9d6da'],
  ['#fbd5e2', '#f3b3c9'],
  ['#e4e8c4', '#cbd296'],
];

const cobalt: Palette = {
  id: 'cobalt',
  name: 'Cobalt',
  scheme: 'light',
  colors: {
    bg: '#ffffff', surface: '#f3f5fc', ink: '#141c4a', muted: '#4b5380', line: '#d5d9ec', border: '#7c84b0',
    header: '#1f3fd0', onHeader: '#ffffff', onHeaderMuted: '#dfe6ff', accent: '#ffd84d', onAccent: '#141c4a',
    good: '#2b9a5b', bad: '#b3202c', onTarget: '#2b95d6',
    danger: '#a3131f', onDanger: '#ffffff', dangerBg: '#fde4e4', envelopeMuted: '#333b69', track: 'rgb(255 255 255 / 75%)',
  },
  envelopes: pastels,
};

const midnight: Palette = {
  id: 'midnight',
  name: 'Midnight',
  scheme: 'dark',
  colors: {
    bg: '#14162a', surface: '#1f2240', ink: '#eef0ff', muted: '#b5bbde', line: '#353a61', border: '#7a82b4',
    header: '#1c2f94', onHeader: '#ffffff', onHeaderMuted: '#cfd8ff', accent: '#ffd84d', onAccent: '#141c4a',
    good: '#5fc792', bad: '#e5555f', onTarget: '#62bdf5',
    danger: '#ffa9ad', onDanger: '#3d0a10', dangerBg: '#4a1f2d', envelopeMuted: '#d3d8f2', track: 'rgb(0 0 0 / 35%)',
  },
  envelopes: [
    ['#22407a', '#2f5599'],
    ['#5a4513', '#77601f'],
    ['#66351f', '#85492e'],
    ['#47357a', '#5d4a98'],
    ['#1d5239', '#2a6d4d'],
    ['#1b4d55', '#28666f'],
    ['#66294a', '#843a62'],
    ['#474d1c', '#60672b'],
  ],
};

const pine: Palette = {
  id: 'pine',
  name: 'Pine',
  scheme: 'dark',
  colors: {
    bg: '#10231e', surface: '#1b362f', ink: '#eef3ea', muted: '#bfcfc5', line: '#35564c', border: '#7d9a8f',
    header: '#1f4a3d', onHeader: '#eef3ea', onHeaderMuted: '#c9dacf', accent: '#ff8f6b', onAccent: '#10231e',
    good: '#6fcf97', bad: '#e8604f', onTarget: '#6cc3f5',
    danger: '#ffb39a', onDanger: '#3b1206', dangerBg: '#4b2a20', envelopeMuted: '#d5e0d6', track: 'rgb(0 0 0 / 32%)',
  },
  envelopes: [
    ['#23584d', '#317365'],
    ['#5b4820', '#77602f'],
    ['#603b2a', '#7d503b'],
    ['#46522a', '#5e6d3a'],
    ['#1f4a5e', '#2d6179'],
    ['#4a3a5c', '#614e77'],
    ['#5e3145', '#7b455c'],
    ['#2b5a34', '#3c7547'],
  ],
};

const sunset: Palette = {
  id: 'sunset',
  name: 'Sunset',
  scheme: 'light',
  colors: {
    bg: '#ffffff', surface: '#fbf1f3', ink: '#3b1230', muted: '#75485f', line: '#ecd6de', border: '#a77a90',
    header: '#8e2450', onHeader: '#ffffff', onHeaderMuted: '#ffdce8', accent: '#ffb155', onAccent: '#3b1230',
    good: '#2b9a5b', bad: '#a1120f', onTarget: '#2b95d6',
    danger: '#a1120f', onDanger: '#ffffff', dangerBg: '#ffe3dc', envelopeMuted: '#5a2a47', track: 'rgb(255 255 255 / 75%)',
  },
  envelopes: [
    ['#ffd7c2', '#ffba98'],
    ['#ffe6a6', '#fbd16b'],
    ['#fbd0dd', '#f4abc2'],
    ['#ead6f7', '#d5b5ec'],
    ['#d3e6f8', '#adcfee'],
    ['#d8ecd2', '#b3d8a8'],
    ['#f5dcd0', '#e6bda8'],
    ['#e3e2ee', '#c5c3db'],
  ],
};

const highContrast: Palette = {
  id: 'high-contrast',
  name: 'High contrast',
  scheme: 'light',
  colors: {
    bg: '#ffffff', surface: '#f2f2f2', ink: '#000000', muted: '#333333', line: '#000000', border: '#000000',
    header: '#000000', onHeader: '#ffffff', onHeaderMuted: '#f0f0f0', accent: '#ffe600', onAccent: '#000000',
    good: '#1c9150', bad: '#9b0000', onTarget: '#0d84cc',
    danger: '#9b0000', onDanger: '#ffffff', dangerBg: '#ffecec', envelopeMuted: '#1a1a1a', track: '#ffffff',
  },
  envelopes: [
    ['#e0edff', '#8fbcff'],
    ['#fff3bf', '#ffd21f'],
    ['#ffe6d9', '#ff9e6b'],
    ['#eee6ff', '#b895ff'],
    ['#ddf7e6', '#63d18c'],
    ['#dcf5f7', '#5cc6d0'],
    ['#ffe3ee', '#ff8db6'],
    ['#f1f4d3', '#c3cf4a'],
  ],
};

export const palettes: Palette[] = [cobalt, midnight, pine, sunset, highContrast];

/** Follows the device between Cobalt and Midnight. */
export const SYSTEM = 'system';

export const resolvePalette = (choice: string, deviceIsDark: boolean): Palette =>
  palettes.find((palette) => palette.id === choice) ?? (deviceIsDark ? midnight : cobalt);
