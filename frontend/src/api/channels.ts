import type { ChannelTarget, UserProfile } from '../types';
import { CHANNELS_BY_TEAM } from '../mocks';
import { currentUser } from './auth';
import { requireTeamPermission } from './teams';

const key = (id: string) => 'napomni.demo.channels.' + id;

function read(teamId: string): ChannelTarget[] {
  const stored = localStorage.getItem(key(teamId));
  // В старых демоданных могло быть несколько чатов. Оставляем первый.
  return stored ? JSON.parse(stored).slice(0, 1) : CHANNELS_BY_TEAM[teamId] ?? [];
}

export async function fetchTeamChannels(teamId: string, signal?: AbortSignal): Promise<ChannelTarget[]> {
  await new Promise<void>(resolve => setTimeout(resolve, 250));
  signal?.throwIfAborted();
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
  if (read(teamId).length) throw new Error('У команды уже есть Telegram-чат. Сначала отключите его.');
  const chat: ChannelTarget = { channelTargetId: crypto.randomUUID(), title, type: 'Telegram', errorMessage: null };
  localStorage.setItem(key(teamId), JSON.stringify([chat]));
  binding.used = true;
}

export function disconnectChat(user: UserProfile, teamId: string, id: string) {
  requireTeamPermission(user, teamId, 'manageChannels');
  const remaining = read(teamId).filter(channel => channel.channelTargetId !== id);
  localStorage.setItem(key(teamId), JSON.stringify(remaining));
}
