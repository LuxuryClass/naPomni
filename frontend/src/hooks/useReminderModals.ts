import { useState } from 'react';
import type { Reminder } from '../types';

type ReminderModal =
  | { kind: 'details'; id: string }
  | { kind: 'form'; initial: Reminder | null };

export function useReminderModals(items: Reminder[]) {
  const [modal, setModal] = useState<ReminderModal | null>(null);
  return {
    form: modal?.kind === 'form' ? modal : null,
    viewedReminder: modal?.kind === 'details' ? items.find(item => item.id === modal.id) : undefined,
    openDetails: (item: Reminder) => setModal({ kind: 'details', id: item.id }),
    openCreate: () => setModal({ kind: 'form', initial: null }),
    openEdit: (item: Reminder) => setModal({ kind: 'form', initial: item }),
    close: () => setModal(null),
  };
}
