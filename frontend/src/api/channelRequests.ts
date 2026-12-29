import { getJson, getOptionalJson, request, requestJson } from './client';
import type { ChannelBindingDto, ChannelBindingStatusDto, ChannelTargetDto } from './dto';

const channelsPath = (teamId: string) => `teams/${teamId}/channels`;
const bindingPath = (teamId: string, bindingId: string) => `${channelsPath(teamId)}/bindings/${bindingId}`;

export function fetchTeamChannels(teamId: string, signal?: AbortSignal) {
  return getJson<ChannelTargetDto[]>(channelsPath(teamId), signal);
}

// Ссылка для перехода в Telegram приходит только при создании привязки.
export function startBinding(teamId: string) {
  return requestJson<ChannelBindingDto>(`${channelsPath(teamId)}/bindings`, { method: 'POST' });
}

export function startReplacement(teamId: string, targetId: string) {
  return requestJson<ChannelBindingDto>(`${channelsPath(teamId)}/${targetId}/replacement`, { method: 'POST' });
}

export function startReconnection(teamId: string, targetId: string) {
  return requestJson<ChannelBindingDto>(`${channelsPath(teamId)}/${targetId}/reconnection`, { method: 'POST' });
}

export function fetchCurrentBinding(teamId: string, signal?: AbortSignal) {
  return getOptionalJson<ChannelBindingStatusDto>(bindingPath(teamId, 'current'), signal);
}

export function fetchBindingStatus(teamId: string, bindingId: string, signal?: AbortSignal) {
  return getJson<ChannelBindingStatusDto>(bindingPath(teamId, bindingId), signal);
}

export async function cancelBinding(teamId: string, bindingId: string) {
  await request(bindingPath(teamId, bindingId), { method: 'DELETE' });
}

export async function disconnectChat(teamId: string, targetId: string) {
  await request(`${channelsPath(teamId)}/${targetId}`, { method: 'DELETE' });
}
