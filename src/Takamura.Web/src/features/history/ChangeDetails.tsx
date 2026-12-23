import { useBudget } from '../../app/budget-context';
import type { Schemas } from '../../api/client';
import { fieldLabel, readChanges, valueText, type Change } from './changes';

/** What an entry changed, folded away until someone asks. Created and deleted rows show their values; changed ones, before and after. */
export function ChangeDetails({ item }: { item: Schemas['HistoryItem'] }) {
  const { envelopes } = useBudget();
  const changes = readChanges(item.action, item.changes);
  if (changes.length === 0) return null;
  const name = (id: number) => envelopes.get(id)?.description;
  const updated = item.action === 'Updated';
  const cell = (change: Change, side: 'before' | 'after') => valueText(change.field, change[side], name).map((text, index) => <div key={index}>{text}</div>);
  return (
    <details>
      <summary>See changes</summary>
      <div className="table-box">
        <table className="table">
          <thead>
            <tr>
              <th scope="col">Field</th>
              {updated ? <><th scope="col">Before</th><th scope="col">After</th></> : <th scope="col">Value</th>}
            </tr>
          </thead>
          <tbody>
            {changes.map((change) => (
              <tr key={change.field}>
                <th scope="row">{fieldLabel(change.field)}</th>
                {updated && <td>{cell(change, 'before')}</td>}
                <td>{cell(change, 'after')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </details>
  );
}
