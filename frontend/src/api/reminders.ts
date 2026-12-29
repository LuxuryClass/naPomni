import type { Reminder, ReminderDraft, ReminderOccurrence, Team } from '../types';
import { ApiError } from './client';
import { expandReminder } from './demoSchedule';
import { dayKey } from '../utils/date';
import { SEED_COMPLETED, SEED_REMINDERS } from '../mocks';
import { currentUser, useDemoAuth } from './auth';
import { requireTeamPermission } from './teams';
import { teamPermissions } from '../utils/teamPermissions';

let store = (useDemoAuth ? SEED_REMINDERS : []).flatMap(schedule => expandReminder(schedule));
for (const item of store) {
  if (SEED_COMPLETED.has(item.id)) {
    item.status = 'Completed';
    item.completedAt = new Date().toISOString();
  }
}

const delay = (ms = 250) => new Promise<void>(r => setTimeout(r, ms));
const uid = () => Math.random().toString(36).slice(2, 10);

export async function fetchReminders(teams: Team[]): Promise<ReminderOccurrence[]> {
  await delay(400);
  const user = currentUser();
  if (!user) throw new Error('Войдите в аккаунт.');
  const ids = new Set(teams.filter(team => teamPermissions(team).view).map(team => team.id));
  return store.filter(r => ids.has(r.teamId)).map(r => ({ ...r }));
}

export async function createReminder(draft: ReminderDraft, teams: Team[]) {
  await delay();
  const user = currentUser();
  requireTeamPermission(user, draft.teamId, 'createReminder', teams);
  const rows = expandReminder({
    ...draft, reminderId: uid(), version: 1, nextFireAt: null,
    authorName: [user?.lastName, user?.name].filter(Boolean).join(' '),
  });
  store = [...rows, ...store];
  return rows;
}

function requireEditable({ reminderId, version }: Reminder, teams: Team[]) {
  const found = store.find(row => row.reminderId === reminderId);
  if (!found) throw new Error('Напоминание не найдено.');
  requireTeamPermission(currentUser(), found.teamId, 'editReminder', teams);
  if (found.version !== version) {
    throw new ApiError(409, { code: 'reminder_version_conflict', message: 'Напоминание изменилось. Обновите страницу.' });
  }
  return found;
}

export async function updateReminder(initial: Reminder, draft: ReminderDraft, teams: Team[]) {
  await delay();
  const { reminderId, version, teamId, authorName } = requireEditable(initial, teams);
  if (draft.teamId !== teamId) throw new Error('Нельзя изменить команду напоминания.');
  const previous = store.filter(row => row.reminderId === reminderId);
  const rows = expandReminder({ ...draft, reminderId, version: version + 1, authorName, nextFireAt: null }, previous);
  store = [...rows, ...store.filter(row => row.reminderId !== reminderId)];
  return rows;
}

export async function setCompletion(initial: ReminderOccurrence, completed: boolean, teams: Team[]) {
  await delay();
  requireEditable(initial, teams);
  const row = store.find(item => item.reminderId === initial.reminderId && item.occurrenceDate === initial.occurrenceDate);
  if (!row) throw new Error('Повторение не найдено.');
  if (!completed && row.occurrenceDate < dayKey(new Date())) {
    throw new Error('Нельзя вернуть в работу напоминание за прошедший день.');
  }
  const updated: ReminderOccurrence = {
    ...row, status: completed ? 'Completed' : 'Pending',
    completedAt: completed ? new Date().toISOString() : null,
  };
  store = store.map(item => item.id === row.id ? updated : item);
  return updated;
}

export async function deleteReminder(reminderId: string, teams: Team[]): Promise<void> {
  await delay();
  const reminder = store.find(row => row.reminderId === reminderId);
  if (!reminder) throw new Error('Напоминание не найдено.');
  requireTeamPermission(currentUser(), reminder.teamId, 'deleteReminder', teams);
  store = store.filter(row => row.reminderId !== reminderId);
}
