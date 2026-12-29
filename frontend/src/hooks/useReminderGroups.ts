import { useEffect, useMemo, useState } from 'react';
import type { ReminderOccurrence } from '../types';
import { getGroup } from '../utils/date';

const titles = { today: 'Сегодня', week: 'Эта неделя', later: 'Далее' };
const monthFormat = new Intl.DateTimeFormat('ru-RU', { month: 'long' });

interface Group {
  key: string;
  title: string;
  reminders: ReminderOccurrence[];
}

export function groupReminders(items: ReminderOccurrence[], today: Date, archiveIds?: Set<string>) {
  const active = new Map<string, Group>();
  const archive = new Map<string, Group>();
  const sorted = [...items].sort((a, b) => Date.parse(a.scheduledAt) - Date.parse(b.scheduledAt));

  for (const reminder of sorted) {
    const period = archiveIds?.has(reminder.id) ? 'archive' : getGroup(reminder, today);
    if (period === 'archive') {
      if (archiveIds && !archiveIds.has(reminder.id)) continue;
      const date = new Date(reminder.occurrenceDate + 'T00:00:00');
      const year = date.getFullYear();
      const key = `${year}-${date.getMonth()}`;
      let month = archive.get(key);
      if (!month) {
        const name = monthFormat.format(date);
        month = { key, title: `${name.charAt(0).toUpperCase()}${name.slice(1)} ${year}`, reminders: [] };
        archive.set(key, month);
      }
      month.reminders.push(reminder);
    } else {
      const group = active.get(period) ?? { key: period, title: titles[period], reminders: [] };
      group.reminders.push(reminder);
      active.set(period, group);
    }
  }

  // В архиве сначала показываем самые свежие месяцы и напоминания.
  const months = [...archive.values()].reverse();
  for (const month of months) month.reminders.reverse();
  return { active: [...active.values()], archive: months };
}

export function useToday() {
  const [today, setToday] = useState(() => new Date());

  useEffect(() => {
    const now = new Date();
    const tomorrow = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1);
    const timer = setTimeout(() => setToday(new Date()), tomorrow.getTime() - now.getTime());
    return () => clearTimeout(timer);
  }, [today]);

  return today;
}

export function useReminderGroups(items: ReminderOccurrence[], today: Date, archiveIds?: Set<string>) {
  return useMemo(() => groupReminders(items, today, archiveIds), [items, today, archiveIds]);
}
