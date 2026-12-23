import { expect, it } from 'vitest';
import { findIcon, iconGroups } from './icons';

const keys = iconGroups.flatMap((group) => Object.keys(group.icons));

it('only offers keys the API accepts, each one once', () => {
  expect(keys.filter((key) => !/^[a-z0-9]+(-[a-z0-9]+)*$/.test(key) || key.length > 50)).toEqual([]);
  expect(new Set(keys).size).toBe(keys.length);
});

it('has a picture for every key it offers and none for others', () => {
  expect(keys.filter((key) => !findIcon(key))).toEqual([]);
  expect(findIcon('made-up')).toBeUndefined();
  expect(findIcon(null)).toBeUndefined();
});
