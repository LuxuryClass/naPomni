import { useCallback, useEffect, useState } from 'react';
import * as api from '../api/reminders';
import { errorMessage } from '../api/client';
import type { ReminderOccurrence, ReminderDraft, Team } from '../types';

export function useReminders(teams: Team[]) {
  const [items, setItems] = useState<ReminderOccurrence[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const reload = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      setItems(await api.fetchReminders(teams));
    } catch (reason) {
      setError(errorMessage(reason, 'Не удалось загрузить напоминания. Попробуйте ещё раз.'));
    } finally {
      setLoading(false);
    }
  }, [teams]);

  useEffect(() => { void reload(); }, [reload]);

  const create = useCallback(async (draft: ReminderDraft) => {
    const rows = await api.createReminder(draft, teams);
    setItems(prev => [...rows, ...prev]);
    return rows[0];
  }, [teams]);

  const update = useCallback(async (initial: ReminderOccurrence, draft: ReminderDraft) => {
    const rows = await api.updateReminder(initial, draft, teams);
    setItems(prev => [...rows, ...prev.filter(item => item.reminderId !== initial.reminderId)]);
    return rows.find(item => item.id === initial.id) ?? rows[0];
  }, [teams]);

  const toggleCompletion = useCallback(async (item: ReminderOccurrence) => {
    const updated = await api.setCompletion(item, item.status !== 'Completed', teams);
    setItems(prev => prev.map(row => row.id === updated.id ? updated : row));
  }, [teams]);

  const remove = useCallback(async (id: string, onRemoved?: () => Promise<void>) => {
    await api.deleteReminder(id, teams);
    try {
      await onRemoved?.();
    } finally {
      setItems(prev => prev.filter(x => x.reminderId !== id));
    }
  }, [teams]);

  return { items, loading, error, reload, create, update, toggleCompletion, remove };
}
