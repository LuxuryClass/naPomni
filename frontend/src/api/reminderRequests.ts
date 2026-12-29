import type { Reminder, ReminderDraft, ReminderOccurrence } from '../types';
import { getJson, request, requestJson } from './client';
import type { ReminderDto, ReminderOccurrenceDto } from './dto';
import { mapOccurrence, mapReminder } from './mappers';

type ReminderRef = Pick<Reminder, 'teamId' | 'reminderId'>;

const teamPath = (teamId: string) => `teams/${teamId}/reminders`;
const reminderPath = ({ teamId, reminderId }: ReminderRef) => `${teamPath(teamId)}/${reminderId}`;

function settings({ title, description, startLocal, timeZoneId, repeatUnit, repeatEvery }: ReminderDraft) {
  return { title, description, startLocal, timeZoneId, repeatUnit, repeatEvery };
}

export async function fetchTeamReminders(teamId: string, signal?: AbortSignal) {
  const rows = await getJson<ReminderDto[]>(teamPath(teamId), signal);
  return rows.map(mapReminder);
}

export async function fetchReminder(ref: ReminderRef, signal?: AbortSignal) {
  return mapReminder(await getJson<ReminderDto>(reminderPath(ref), signal));
}

export async function createReminder(draft: ReminderDraft) {
  const dto = await requestJson<ReminderDto>(teamPath(draft.teamId), {
    method: 'POST', body: settings(draft),
  });
  return mapReminder(dto);
}

export async function updateReminder(initial: Reminder, draft: ReminderDraft) {
  if (initial.teamId !== draft.teamId) throw new Error('Нельзя изменить команду напоминания.');
  const dto = await requestJson<ReminderDto>(reminderPath(initial), {
    method: 'PUT', body: { ...settings(draft), version: initial.version },
  });
  return mapReminder(dto);
}

export async function deleteReminder(ref: ReminderRef) {
  await request(reminderPath(ref), { method: 'DELETE' });
}

export async function setCompletion(item: ReminderOccurrence, completed: boolean) {
  const action = completed ? 'complete' : 'reopen';
  const dto = await requestJson<ReminderOccurrenceDto>(`${reminderPath(item)}/${action}`, {
    method: 'POST', body: { occurrenceDate: item.occurrenceDate, version: item.version },
  });
  return mapOccurrence(dto);
}

export async function retryDelivery(teamId: string, deliveryId: string) {
  await request(`teams/${teamId}/deliveries/${deliveryId}/retry`, { method: 'POST' });
}
