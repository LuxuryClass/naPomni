import { mapOccurrence } from './mappers';
import { dayKey } from '../utils/date';
import { ApiError, getJson } from './client';
import type { ReminderOccurrenceDto } from './dto';

export async function fetchDayReminders(date: Date, signal?: AbortSignal) {
  const items = await getJson<ReminderOccurrenceDto[]>(`reminders?date=${dayKey(date)}`, signal);
  if (!Array.isArray(items)) {
    throw new ApiError(200, { code: 'invalid_response', message: 'В ответе сервера нет списка напоминаний.' });
  }
  return items.map(mapOccurrence);
}
