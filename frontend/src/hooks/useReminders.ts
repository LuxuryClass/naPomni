import { useCallback, useEffect, useRef, useState } from 'react';
import { useDemoAuth } from '../api/auth';
import * as demo from '../api/reminders';
import * as server from '../api/reminderRequests';
import { calendarItems, loadCalendar, monthStart, type CalendarData } from '../api/reminderCalendar';
import { ApiError, errorMessage } from '../api/client';
import type { ReminderOccurrence, ReminderDraft, Team } from '../types';
import { occurrenceKey } from '../types';
import { useToday } from './useReminderGroups';

export function useReminders(teams: Team[]) {
  const today = useToday();
  const [items, setItems] = useState<ReminderOccurrence[]>([]);
  const [archiveIds, setArchiveIds] = useState<Set<string>>();
  const [loading, setLoading] = useState(true);
  const [updating, setUpdating] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [nextMonth, setNextMonth] = useState<number>();
  const cache = useRef<CalendarData | undefined>(undefined);
  const request = useRef<AbortController | undefined>(undefined);
  const periods = useRef(new Set<number>());

  const load = useCallback(async (refresh = false) => {
    request.current?.abort();
    if (refresh) cache.current = undefined;
    const controller = new AbortController();
    request.current = controller;
    const { signal } = controller;
    setUpdating(true);
    setError(null);
    try {
      if (useDemoAuth || !teams.length) {
        const rows = teams.length ? await demo.fetchReminders(teams) : [];
        if (!signal.aborted) setItems(rows);
        return;
      }

      const data = await loadCalendar([...periods.current], signal, cache.current);
      if (signal.aborted) return;
      cache.current = data;
      setItems(calendarItems(data));
      setArchiveIds(new Set(data.archive.map(row => row.id)));
      const now = new Date();
      let offset = 0;
      while (data.months.has(monthStart(now, offset))) offset++;
      setNextMonth(monthStart(now, offset));
    } catch (reason) {
      if (!signal.aborted) setError(errorMessage(reason, 'Не удалось загрузить напоминания. Попробуйте ещё раз.'));
    } finally {
      if (!signal.aborted) {
        request.current = undefined;
        setUpdating(false);
        setLoading(false);
      }
    }
  }, [teams]);

  useEffect(() => {
    periods.current = new Set([monthStart(today), monthStart(today, 1)]);
    cache.current = undefined;
    setNextMonth(undefined);
    setItems([]);
    setLoading(true);
    void load();
    return () => request.current?.abort();
  }, [load, today]);

  function loadMonth(date: Date, includeNext = false) {
    if (useDemoAuth || !teams.length) return;
    const key = monthStart(date);
    const size = periods.current.size;
    periods.current.add(key);
    if (includeNext) periods.current.add(monthStart(date, 1));
    if (periods.current.size !== size) void load();
  }

  async function mutate<T>(action: () => Promise<T>) {
    try {
      return await action();
    } catch (reason) {
      if (reason instanceof ApiError && [404, 409].includes(reason.status)) await load(true);
      throw reason;
    }
  }

  async function save(draft: ReminderDraft, initial?: ReminderOccurrence) {
    if (useDemoAuth) {
      const rows = initial ? await demo.updateReminder(initial, draft, teams) : await demo.createReminder(draft, teams);
      setItems(prev => [...rows, ...prev.filter(item => item.reminderId !== initial?.reminderId)]);
      return (rows.find(row => row.id === initial?.id) ?? rows[0]).id;
    }
    const saved = await mutate(() => initial ? server.updateReminder(initial, draft) : server.createReminder(draft));
    const date = saved.startLocal.slice(0, 10);
    periods.current.add(monthStart(new Date(saved.startLocal)));
    // Сохранение вернуло настройки серии. Даты и статусы повторений рассчитывает сервер.
    await load(true);
    return initial && initial.startLocal === saved.startLocal ? initial.id : occurrenceKey(saved.reminderId, date);
  }

  function updateRows(transform: (rows: ReminderOccurrence[]) => ReminderOccurrence[]) {
    setItems(transform);
    if (useDemoAuth) return;
    const data = cache.current;
    if (data) {
      data.archive = transform(data.archive);
      for (const [month, rows] of data.months) data.months.set(month, transform(rows));
    }
    // Запрос, начатый до изменения, может вернуть устаревшие данные.
    if (request.current) void load();
  }

  async function toggleCompletion(item: ReminderOccurrence) {
    const completed = item.status !== 'Completed';
    const updated = await mutate(() => useDemoAuth
      ? demo.setCompletion(item, completed, teams)
      : server.setCompletion(item, completed));
    updateRows(rows => rows.map(row => row.id === updated.id ? updated : row));
  }

  async function remove(item: ReminderOccurrence, onRemoved: () => Promise<void>) {
    await mutate(() => useDemoAuth
      ? demo.deleteReminder(item.reminderId, teams)
      : server.deleteReminder(item));
    await onRemoved();
    updateRows(rows => rows.filter(row => row.reminderId !== item.reminderId));
  }

  return { items, today, archiveIds, loading, updating, error, reload: () => load(true), loadMonth, nextMonth, save, toggleCompletion, remove };
}
