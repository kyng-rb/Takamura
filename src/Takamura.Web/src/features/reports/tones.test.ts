import { describe, expect, it } from 'vitest';
import { areSavings, partsOf, toneOf, verdictOf } from './tones';

const everyday = (spent: number, assigned = 100) => ({ spent, assigned, savings: false });
const saving = (spent: number, assigned = 100) => ({ spent, assigned, savings: true });

describe('partsOf', () => {
  it.each([98, 100, 102])('is on target from 98%% to 102%% of what was assigned: %d', (spent) => {
    expect(partsOf(everyday(spent), 2)).toEqual([{ tone: 'onTarget', amount: spent }]);
    expect(partsOf(saving(spent), 2)).toEqual([{ tone: 'onTarget', amount: spent }]);
  });

  it('is good under what was assigned and bad past it, for everyday envelopes', () => {
    expect(partsOf(everyday(97.99), 2)).toEqual([{ tone: 'good', amount: 97.99 }]);
    expect(partsOf(everyday(110), 2)).toEqual([{ tone: 'good', amount: 100 }, { tone: 'bad', amount: 10 }]);
    expect(partsOf(everyday(10, 0), 2)).toEqual([{ tone: 'bad', amount: 10 }]);
  });

  it('is the other way around for savings', () => {
    expect(partsOf(saving(97.99), 2)).toEqual([{ tone: 'bad', amount: 97.99 }]);
    expect(partsOf(saving(110), 2)).toEqual([{ tone: 'good', amount: 110 }]);
    expect(partsOf(saving(10, 0), 2)).toEqual([{ tone: 'good', amount: 10 }]);
  });

  it('follows the range of the budget', () => {
    expect(partsOf(everyday(95), 5)[0]!.tone).toBe('onTarget');
    expect(partsOf(everyday(99.99), 0)[0]!.tone).toBe('good');
    expect(partsOf(everyday(100), 0)[0]!.tone).toBe('onTarget');
  });

  it('draws nothing when nothing was spent', () => {
    expect(partsOf(everyday(0), 2)).toEqual([]);
    expect(partsOf(saving(0, 0), 2)).toEqual([]);
  });
});

it('has one tone for the whole bar, even with nothing spent', () => {
  expect(toneOf(everyday(110), 2)).toBe('bad');
  expect(toneOf(everyday(0), 2)).toBe('good');
  expect(toneOf(saving(0), 2)).toBe('bad');
  expect(toneOf(saving(0, 0), 2)).toBeNull();
});

it('says it in words too', () => {
  expect(verdictOf(everyday(101), 2)).toBe('On target');
  expect(verdictOf(everyday(110), 2)).toBe('Over by $10.00');
  expect(verdictOf(everyday(50), 2)).toBeNull();
  expect(verdictOf(saving(50), 2)).toBe('Short by $50.00');
});

it('treats a group as savings only when all of it is', () => {
  expect(areSavings([{ type: 'Saving' }, { type: 'SinkingFund' }])).toBe(true);
  expect(areSavings([{ type: 'Saving' }, { type: 'Regular' }])).toBe(false);
  expect(areSavings([])).toBe(false);
});
