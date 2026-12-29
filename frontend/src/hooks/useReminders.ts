import { useCallback, useEffect, useState } from 'react';
import * as api from '../api/reminders';
import { errorMessage } from '../api/client';
import type { Reminder, ReminderDraft } from '../types';

export function useReminders() {
  const [items, setItems] = useState<Reminder[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const reload = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      setItems(await api.fetchReminders());
    } catch (reason) {
      setError(errorMessage(reason, 'Не удалось загрузить напоминания. Попробуйте ещё раз.'));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void reload(); }, [reload]);

  const create = useCallback(async (draft: ReminderDraft) => {
    const r = await api.createReminder(draft);
    setItems(prev => [r, ...prev]);
    return r;
  }, []);

  const update = useCallback(async (id: string, patch: Partial<Reminder>) => {
    const r = await api.updateReminder(id, patch);
    setItems(prev => prev.map(x => (x.id === id ? r : x)));
  }, []);

  const remove = useCallback(async (id: string, onRemoved?: () => Promise<void>) => {
    await api.deleteReminder(id);
    try {
      await onRemoved?.();
    } finally {
      setItems(prev => prev.filter(x => x.id !== id));
    }
  }, []);

  return { items, loading, error, reload, create, update, remove };
}
