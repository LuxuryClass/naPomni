import { useState } from 'react';
import type { Reminder } from '../../../types';
import { getReminderStatus } from '../../../utils/reminderStatus';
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
  const [saving, setSaving] = useState(false);
  const status = getReminderStatus(reminder);

  const label = LABELS[status];

  const handleClick = async () => {
    if (saving) return;

    setSaving(true);
    try {
      await onComplete(reminder.id);
    } finally {
      setSaving(false);
    }
  };

  return (
    <span className={s.controls}>
      <button
        type="button"
        className={`${s.status} ${s[status]} ${s[size]}`}
        aria-label={`${label}. ${status === 'completed' ? 'Отменить выполнение' : 'Отметить выполненным'}`}
        aria-disabled={saving}
        aria-pressed={status === 'completed'}
        aria-busy={saving}
        onClick={handleClick}
      >
        {label}
      </button>
    </span>
  );
}
