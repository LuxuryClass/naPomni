import { useState } from 'react';
import type { ReminderOccurrence } from '../types';

type ReminderModal =
  | { kind: 'details'; id: string }
  | { kind: 'form'; initial: ReminderOccurrence | null };

export function useReminderModals(items: ReminderOccurrence[]) {
  const [modal, setModal] = useState<ReminderModal | null>(null);
  return {
    form: modal?.kind === 'form' ? modal : null,
    viewedReminder: modal?.kind === 'details' ? items.find(item => item.id === modal.id) : undefined,
    openDetails: (item: ReminderOccurrence) => setModal({ kind: 'details', id: item.id }),
    openCreate: () => setModal({ kind: 'form', initial: null }),
    openEdit: (item: ReminderOccurrence) => setModal({ kind: 'form', initial: item }),
    close: () => setModal(null),
  };
}
