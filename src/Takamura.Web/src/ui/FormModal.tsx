import { Button, Modal } from '@mantine/core';
import { useMediaQuery } from '@mantine/hooks';
import type { FormEvent, ReactNode } from 'react';
import { ApiError } from '../api/client';

type Props = {
  opened: boolean;
  title: string;
  submit: string;
  busy: boolean;
  error: Error | null;
  onClose: () => void;
  onSubmit: (event: FormEvent<HTMLFormElement>) => void;
  children: ReactNode;
  /** Beside the buttons, like Delete. */
  extra?: ReactNode;
  size?: string;
  /** Shows the form without letting anything change: viewers, closed months. */
  readOnly?: boolean;
};

/** A form over the page, full screen on a phone. It shows every message the API answered (C8), the only place that validates. */
export function FormModal({ opened, title, submit, busy, error, onClose, onSubmit, children, extra, size = 'lg', readOnly }: Props) {
  const isPhone = useMediaQuery('(max-width: 620px)');
  return (
    <Modal opened={opened} onClose={onClose} title={<strong>{title}</strong>} size={size} fullScreen={isPhone} closeButtonProps={{ 'aria-label': 'Close' }}>
      <form onSubmit={onSubmit} noValidate className="stack" style={{ gap: 18 }}>
        <fieldset disabled={readOnly} className="stack" style={{ border: 0, margin: 0, padding: 0, minWidth: 0, gap: 18 }}>
          {children}
        </fieldset>
        {error && <FormErrors error={error} />}
        <div className="row between">
          <div className="row">{!readOnly && extra}</div>
          <div className="row">
            <Button type="button" variant="default" onClick={onClose}>
              {readOnly ? 'Close' : 'Cancel'}
            </Button>
            {!readOnly && (
              <Button type="submit" loading={busy}>
                {submit}
              </Button>
            )}
          </div>
        </div>
      </form>
    </Modal>
  );
}

export function FormErrors({ error }: { error: Error }) {
  const messages = error instanceof ApiError ? error.messages : [error.message];
  return (
    <div className="notice" data-tone="danger" role="alert">
      <ul>
        {messages.map((message) => (
          <li key={message}>{message}</li>
        ))}
        {error instanceof ApiError && error.isStale && <li>The latest version is loaded. Check it and save again.</li>}
      </ul>
    </div>
  );
}
