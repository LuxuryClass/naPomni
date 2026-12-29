import { useState } from 'react';
import { useDemoAuth } from '../api/auth';
import { fetchReminder } from '../api/reminderRequests';
import { errorMessage } from '../api/client';
import { getGroup } from '../utils/date';
import type { ReminderOccurrence } from '../types';

type ReminderModal =
  | { kind: 'details'; id: string }
  | { kind: 'form'; initial: ReminderOccurrence | null };

export function useReminderModals(items: ReminderOccurrence[], show: (text: string) => void) {
  const [modal, setModal] = useState<ReminderModal | null>(null);

  async function openEdit(item: ReminderOccurrence) {
    if (useDemoAuth || getGroup(item) !== 'archive') {
      setModal({ kind: 'form', initial: item });
      return;
    }
    // У прошлых повторений может быть старое расписание серии.
    try {
      const current = await fetchReminder(item);
      setModal(previous => previous?.kind === 'details' && previous.id === item.id
        ? { kind: 'form', initial: { ...item, ...current } }
        : previous);
    } catch (reason) {
      show(errorMessage(reason, 'Не удалось загрузить напоминание.'));
    }
  }

  return {
    form: modal?.kind === 'form' ? modal : null,
    viewedReminder: modal?.kind === 'details' ? items.find(item => item.id === modal.id) : undefined,
    openDetails: (item: ReminderOccurrence) => setModal({ kind: 'details', id: item.id }),
    openCreate: () => setModal({ kind: 'form', initial: null }),
    openEdit,
    close: () => setModal(null),
  };
}
