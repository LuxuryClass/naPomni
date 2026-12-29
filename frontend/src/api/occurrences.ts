import { mapOccurrence } from './mappers';
import { dayKey } from '../utils/date';
import { ApiError, getJson } from './client';
import type { ReminderOccurrenceDto } from './dto';

async function fetchOccurrences(path: string, signal?: AbortSignal) {
  const items = await getJson<ReminderOccurrenceDto[]>(path, signal);
  if (!Array.isArray(items)) {
    throw new ApiError(200, { code: 'invalid_response', message: 'В ответе сервера нет списка напоминаний.' });
  }
  return items.map(mapOccurrence);
}

export function fetchDayReminders(date: Date, signal?: AbortSignal) {
  return fetchOccurrences(`reminders?date=${dayKey(date)}`, signal);
}

// У серии может быть несколько отправок. Нужна отправка именно выбранного повторения.
export async function fetchOccurrenceDelivery(teamId: string, reminderId: string, date: string, signal?: AbortSignal) {
  const rows = await fetchDayReminders(new Date(date + 'T00:00:00'), signal);
  const row = rows.find(item =>
    item.teamId === teamId && item.reminderId === reminderId && item.occurrenceDate === date);
  if (!row) throw new ApiError(404, { message: 'Повторение не найдено. Обновите список напоминаний.' });
  return row.lastDelivery;
}

export function fetchCalendar(date: Date, teamId?: string, signal?: AbortSignal) {
  const query = new URLSearchParams({
    year: String(date.getFullYear()),
    month: String(date.getMonth() + 1),
  });
  if (teamId) query.set('teamId', teamId);
  return fetchOccurrences(`reminders/calendar?${query}`, signal);
}

export function fetchArchive(teamId?: string, signal?: AbortSignal) {
  const query = teamId ? '?' + new URLSearchParams({ teamId }) : '';
  return fetchOccurrences(`reminders/archive${query}`, signal);
}
