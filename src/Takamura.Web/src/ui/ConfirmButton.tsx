import { Button, Modal, type ButtonProps } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import type { ReactNode } from 'react';

type Props = ButtonProps & {
  /** The question, like "Delete this bill?". */
  title: string;
  /** What happens and whether it can be undone. */
  body: ReactNode;
  confirm: string;
  onConfirm: () => void;
  children: ReactNode;
  tone?: 'danger' | 'solid';
};

/** A button that asks before it acts. */
export function ConfirmButton({ title, body, confirm, onConfirm, children, tone = 'danger', ...button }: Props) {
  const [opened, { open, close }] = useDisclosure();
  return (
    <>
      <Button variant="default" {...button} onClick={open}>
        {children}
      </Button>
      <Modal opened={opened} onClose={close} title={<strong>{title}</strong>} closeButtonProps={{ 'aria-label': 'Close' }}>
        <div className="stack">
          <div>{body}</div>
          <div className="row" style={{ justifyContent: 'flex-end' }}>
            <Button variant="default" onClick={close} data-autofocus>
              Cancel
            </Button>
            <Button
              variant={tone}
              onClick={() => {
                close();
                onConfirm();
              }}
            >
              {confirm}
            </Button>
          </div>
        </div>
      </Modal>
    </>
  );
}
