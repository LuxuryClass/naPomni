import { useRef, useState } from 'react';
import type { Reminder } from '../../../types';
import s from './ReminderStatus.module.css';

const LABELS = {
  pending: 'Ожидает',
  completed: 'Выполнено',
  overdue: 'Просрочено',
};

interface Props {
  reminder: Reminder;
  size?: 'small' | 'large';
  onComplete: (id: string) => Promise<void>;
}

export function ReminderStatus({ reminder, size = 'small', onComplete }: Props) {
  const statusButton = useRef<HTMLButtonElement>(null);
  const [confirming, setConfirming] = useState(false);
  const [saving, setSaving] = useState(false);
  let status: keyof typeof LABELS = 'pending';
  if (reminder.completed) {
    status = 'completed';
  } else if (Date.parse(reminder.date) < Date.now()) {
    status = 'overdue';
  }

  const showConfirmation = confirming && status !== 'completed';
  const label = showConfirmation ? 'Выполнить?' : LABELS[status];
  const unavailable = status === 'completed' || saving;

  const handleClick = async () => {
    if (unavailable) return;
    if (!confirming) {
      setConfirming(true);
      return;
    }

    setSaving(true);
    try {
      await onComplete(reminder.id);
    } finally {
      setSaving(false);
      setConfirming(false);
    }
  };

  return (
    <span className={s.controls}>
      <button
        ref={statusButton}
        type="button"
        className={`${s.status} ${s[status]} ${s[size]}`}
        aria-label={status === 'completed' || showConfirmation ? label : `${label}. Отметить выполненным`}
        aria-disabled={unavailable}
        aria-busy={saving}
        onClick={handleClick}
      >
        {label}
      </button>
      {showConfirmation && (
        <button
          type="button"
          className={s.cancel}
          disabled={saving}
          onClick={() => {
            setConfirming(false);
            statusButton.current?.focus();
          }}
        >
          Отмена
        </button>
      )}
    </span>
  );
}
