import type { ChannelTarget, UserProfile } from '../types';
import { CHANNELS_BY_TEAM } from '../mocks';
import { currentUser } from './auth';
import { requireTeamPermission } from './teams';

const key = (id: string) => 'napomni.demo.channels.' + id;

function read(teamId: string): ChannelTarget[] {
  const stored = localStorage.getItem(key(teamId));
  return stored ? JSON.parse(stored) : CHANNELS_BY_TEAM[teamId] ?? [];
}

export async function fetchTeamChannels(teamId: string): Promise<ChannelTarget[]> {
  await new Promise<void>(resolve => setTimeout(resolve, 250));
  if (!teamId) return [];
  requireTeamPermission(currentUser(), teamId, 'view');
  return read(teamId).map(channel => ({ ...channel }));
}

export function startBinding(user: UserProfile, teamId: string) {
  requireTeamPermission(user, teamId, 'manageChannels');
  return { teamId, expiresAt: Date.now() + 3600000, used: false };
}

export function connectDemoChat(user: UserProfile, binding: ReturnType<typeof startBinding>, name: string) {
  const { teamId } = binding;
  requireTeamPermission(user, teamId, 'manageChannels');
  if (binding.used || Date.now() >= binding.expiresAt) throw new Error('Начните подключение заново.');
  const title = name.trim();
  if (!title) throw new Error('Введите название тестовой группы.');
  const channels = read(teamId);
  if (channels.some(c => c.title.toLowerCase() === title.toLowerCase())) {
    throw new Error('Группа с таким названием уже подключена к команде.');
  }
  const chat: ChannelTarget = { channelTargetId: crypto.randomUUID(), title, type: 'Telegram', errorMessage: null };
  localStorage.setItem(key(teamId), JSON.stringify([...channels, chat]));
  binding.used = true;
}

export function disconnectChat(user: UserProfile, teamId: string, id: string) {
  requireTeamPermission(user, teamId, 'manageChannels');
  const remaining = read(teamId).filter(channel => channel.channelTargetId !== id);
  localStorage.setItem(key(teamId), JSON.stringify(remaining));
}
