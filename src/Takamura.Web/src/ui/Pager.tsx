import { Button } from '@mantine/core';

type Props = { page: number; pageSize: number; totalCount: number; onChange: (page: number) => void };

export function Pager({ page, pageSize, totalCount, onChange }: Props) {
  const pages = Math.max(1, Math.ceil(totalCount / pageSize));
  if (pages === 1) return null;
  return (
    <nav className="row between" aria-label="Pages">
      <Button variant="default" disabled={page <= 1} onClick={() => onChange(page - 1)}>Previous</Button>
      <span className="muted">Page {page} of {pages}</span>
      <Button variant="default" disabled={page >= pages} onClick={() => onChange(page + 1)}>Next</Button>
    </nav>
  );
}
