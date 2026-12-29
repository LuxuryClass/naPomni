import type { TeamDraft, TeamMember } from '../types';
import { getJson, request, requestJson } from './client';
import type { TeamDto } from './dto';
import { mapTeam } from './mappers';

function settings({ name, color, icon }: TeamDraft) {
  return { name: name.trim(), color, icon: icon ?? null };
}

export async function fetchTeams(signal?: AbortSignal) {
  const teams = await getJson<TeamDto[]>('teams', signal);
  return teams.map(mapTeam);
}

export function fetchMembers(teamId: string, signal?: AbortSignal) {
  return getJson<TeamMember[]>(`teams/${teamId}/members`, signal);
}

export async function createTeam(draft: TeamDraft) {
  return mapTeam(await requestJson<TeamDto>('teams', { method: 'POST', body: settings(draft) }));
}

export async function updateTeam(teamId: string, draft: TeamDraft) {
  return mapTeam(await requestJson<TeamDto>(`teams/${teamId}`, { method: 'PUT', body: settings(draft) }));
}

export async function deleteTeam(teamId: string) {
  await request(`teams/${teamId}`, { method: 'DELETE' });
}

export async function leaveTeam(teamId: string) {
  await request(`teams/${teamId}/leave`, { method: 'POST' });
}
