import { Button, Skeleton } from '@mantine/core';
import { ArrowClockwiseIcon } from '@phosphor-icons/react';
import type { UseQueryResult } from '@tanstack/react-query';
import { useEffect, type ReactNode } from 'react';

type PageProps = { title: string; lead?: ReactNode; above?: ReactNode; aside?: ReactNode; children: ReactNode; name?: string };

/** A screen: the coloured field with its title and main figures, then its content. */
export function Page({ title, lead, above, aside, children, name = title }: PageProps) {
  useEffect(() => {
    document.title = `${name} · Takamura`;
  }, [name]);
  return (
    <>
      <div className="band">
        <div className="intro">
          <div className="lead">
            {above}
            <h1>{title}</h1>
            {typeof lead === 'string' ? <p>{lead}</p> : lead}
          </div>
          {aside}
        </div>
      </div>
      <main id="content" className="page" tabIndex={-1}>
        {children}
      </main>
    </>
  );
}

export function Stats({ items }: { items: { label: string; value: string; note?: string }[] }) {
  return (
    <dl className="stats">
      {items.map((item) => (
        <div key={item.label}>
          <dt>{item.label}</dt>
          <dd>
            {item.value}
            {item.note && <small>{item.note}</small>}
          </dd>
        </div>
      ))}
    </dl>
  );
}

export function Empty({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className="panel stack" role="status">
      <h2 className="section-title">{title}</h2>
      {children}
    </div>
  );
}

export function Failed({ error, retry }: { error: Error; retry: () => void }) {
  return (
    <div className="notice" data-tone="danger" role="alert">
      <span>{error.message}</span>
      <Button variant="solid" leftSection={<ArrowClockwiseIcon aria-hidden />} onClick={retry}>
        Try again
      </Button>
    </div>
  );
}

/** Shows a read: bones while it loads, the error with a way to retry, then its data. */
export function Loaded<T>({ query, children, height = 160 }: { query: UseQueryResult<T, Error>; children: (data: T) => ReactNode; height?: number }) {
  if (query.data !== undefined) return <>{children(query.data)}</>;
  if (query.isError) return <Failed error={query.error} retry={() => void query.refetch()} />;
  return (
    <div role="status" aria-label="Loading" className="stack">
      <Skeleton height={28} width="40%" radius="md" />
      <Skeleton height={height} radius="lg" />
    </div>
  );
}
