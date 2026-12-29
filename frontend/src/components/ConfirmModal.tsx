import type { ReactNode } from 'react';
import { Button, Modal } from '@skbkontur/react-ui';

interface ActionsProps {
  confirmText: string;
  cancelText?: string;
  tone?: 'danger' | 'accent' | 'primary';
  busy?: boolean;
  large?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

export function ConfirmActions({
  confirmText, cancelText = 'Отменить', tone = 'danger', busy, large, onConfirm, onCancel,
}: ActionsProps) {
  const size = large ? 'large' : 'small';
  return (
    <>
      <Button size={size} use={tone === 'primary' ? 'accent' : tone}
        className={tone === 'primary' ? 'reminder-primary' : undefined}
        loading={busy} onClick={onConfirm}>
        {confirmText}
      </Button>
      <Button size={size} disabled={busy} onClick={onCancel}>{cancelText}</Button>
    </>
  );
}

interface Props extends ActionsProps {
  title?: string;
  labelledBy?: string;
  width?: number;
  centered?: boolean;
  actionsClassName?: string;
  children: ReactNode;
}

export function ConfirmModal({ title, labelledBy, width = 520, centered, actionsClassName, children, ...actions }: Props) {
  return (
    <Modal width={`min(${width}px, 96vw)`} onClose={actions.onCancel} disableClose={actions.busy}
      alignTop={actions.large && !centered} noClose={actions.large}
      mobileAppearance={centered ? 'center' : actions.large ? 'top' : undefined}
      aria-labelledby={labelledBy}>
      {title && <Modal.Header>{title}</Modal.Header>}
      <Modal.Body>{children}</Modal.Body>
      <Modal.Footer>
        <div className={actionsClassName ?? 'reminder-actions'}>
          <ConfirmActions {...actions} />
        </div>
      </Modal.Footer>
    </Modal>
  );
}
