import type { ReminderOccurrence } from '../types';
import { fetchArchive, fetchCalendar } from './occurrences';

export function monthStart(date: Date, offset = 0) {
  return new Date(date.getFullYear(), date.getMonth() + offset, 1).getTime();
}

export type CalendarData = {
  months: Map<number, ReminderOccurrence[]>;
  archive: ReminderOccurrence[];
};

export async function loadCalendar(months: number[], signal: AbortSignal, cached?: CalendarData): Promise<CalendarData> {
  const missing = [...new Set(months)].filter(key => !cached?.months.has(key));
  const [archive, pages] = await Promise.all([
    cached?.archive ?? fetchArchive(undefined, signal),
    Promise.all(missing.map(async key => {
      const rows = await fetchCalendar(new Date(key), undefined, signal);
      return [key, rows] as const;
    })),
  ]);
  return { archive, months: new Map([...(cached?.months ?? []), ...pages]) };
}

export function calendarItems(data: CalendarData) {
  // Архив и календарь могут содержать одно и то же повторение.
  const byId = new Map(data.archive.map(row => [row.id, row]));
  for (const rows of data.months.values()) {
    for (const row of rows) byId.set(row.id, row);
  }
  return [...byId.values()];
}
