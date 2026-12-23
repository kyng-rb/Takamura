import type { Schemas } from '../../api/client';

export const typeNames: Record<Schemas['SubCategoryType'], string> = { Regular: 'Everyday', Saving: 'Saving', SinkingFund: 'Sinking fund' };
export const typeOptions = Object.entries(typeNames).map(([value, label]) => ({ value, label }));
