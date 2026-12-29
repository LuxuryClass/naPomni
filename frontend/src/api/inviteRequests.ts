import { ApiError, getJson, request, requestJson } from './client';
import type { TeamDto, TeamInviteDto } from './dto';

const invitePath = (teamId: string) => `teams/${teamId}/invite`;

export async function fetchInvite(teamId: string, signal?: AbortSignal) {
  try {
    return await getJson<TeamInviteDto>(invitePath(teamId), signal);
  } catch (error) {
    if (error instanceof ApiError && error.code === 'invite_token_unavailable') {
      return { status: 'Unavailable' } as const;
    }
    throw error;
  }
}

export function createInvite(teamId: string) {
  return requestJson<TeamInviteDto>(invitePath(teamId), { method: 'POST' });
}

export async function revokeInvite(teamId: string) {
  await request(invitePath(teamId), { method: 'DELETE' });
}

export async function previewInvite(token: string, signal?: AbortSignal) {
  const team = await requestJson<Omit<TeamDto, 'role'>>('invites/preview', {
    method: 'POST', body: { token }, signal,
  });
  return { id: team.teamId, name: team.name };
}

export async function joinTeam(teamId: string, token: string) {
  const team = await requestJson<TeamDto>(`teams/${teamId}/join`, { method: 'POST', body: { token } });
  return team.teamId;
}
