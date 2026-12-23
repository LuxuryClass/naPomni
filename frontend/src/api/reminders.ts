import type { Reminder, ReminderDraft } from '../types';
import { SEED_REMINDERS } from '../mocks';
import { currentUser } from './auth';
import { fetchTeams, requireTeamPermission } from './teams';
import { teamPermissions } from '../utils/teamPermissions';

let store: Reminder[] = [...SEED_REMINDERS];

const delay = (ms = 250) => new Promise<void>(r => setTimeout(r, ms));
const uid = () => Math.random().toString(36).slice(2, 10);

export async function fetchReminders(): Promise<Reminder[]> {
  await delay(400);
  const user = currentUser();
  if (!user) throw new Error('Войдите в аккаунт.');
  const ids = new Set(fetchTeams(user).filter(team => teamPermissions(team).view).map(team => team.id));
  return store.filter(r => ids.has(r.teamId)).map(r => ({ ...r }));
}

export async function createReminder(draft: ReminderDraft): Promise<Reminder> {
  await delay();
  requireTeamPermission(currentUser(), draft.teamId, 'createReminder');
  const r: Reminder = { id: uid(), ...draft };
  store = [r, ...store];
  return { ...r };
}

export async function updateReminder(id: string, patch: Partial<Reminder>): Promise<Reminder> {
  await delay();
  const found = store.find(r => r.id === id);
  if (!found) throw new Error('Напоминание не найдено.');
  requireTeamPermission(currentUser(), found.teamId, 'editReminder');
  if (patch.teamId !== undefined && patch.teamId !== found.teamId) {
    throw new Error('Нельзя изменить команду напоминания.');
  }
  const updated = { ...found, ...patch, id, teamId: found.teamId };
  store = store.map(r => r.id === id ? updated : r);
  return { ...updated };
}

export async function deleteReminder(id: string): Promise<void> {
  await delay();
  const reminder = store.find(r => r.id === id);
  if (!reminder) throw new Error('Напоминание не найдено.');
  requireTeamPermission(currentUser(), reminder.teamId, 'deleteReminder');
  store = store.filter(r => r.id !== id);
}
