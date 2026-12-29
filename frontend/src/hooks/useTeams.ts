import { useCallback, useEffect } from 'react';
import { useDemoAuth } from '../api/auth';
import * as demo from '../api/teams';
import * as server from '../api/teamRequests';
import { useAsync } from './useAsync';
import type { TeamAction, TeamDraft, UserProfile } from '../types';

export function useTeams(user: UserProfile) {
  const loadDemo = useCallback(async () => demo.fetchTeams(user), [user]);
  const { state, reload, updateData } = useAsync(useDemoAuth ? loadDemo : server.fetchTeams);

  useEffect(() => {
    if (!useDemoAuth) return;
    const refresh = (event: StorageEvent) => {
      if (event.key === 'napomni.demo.sharedTeams') reload();
    };
    window.addEventListener('storage', refresh);
    return () => window.removeEventListener('storage', refresh);
  }, [reload]);

  async function createTeam(draft: TeamDraft) {
    const team = useDemoAuth ? demo.createTeam(user.id, draft) : await server.createTeam(draft);
    updateData(previous => [...previous, team]);
    return team;
  }

  async function updateTeam(teamId: string, action: TeamAction) {
    if (useDemoAuth) {
      demo.applyTeamAction(user, teamId, action);
      const teams = demo.fetchTeams(user);
      updateData(() => teams);
    } else if (action.type === 'edit') {
      const updated = await server.updateTeam(teamId, action.draft);
      updateData(teams => teams.map(team => team.id === teamId ? updated : team));
    } else if (action.type === 'delete' || action.type === 'leave') {
      if (action.type === 'delete') await server.deleteTeam(teamId);
      else await server.leaveTeam(teamId);
      updateData(teams => teams.filter(team => team.id !== teamId));
    } else if (action.type === 'exclude') {
      await server.removeMember(teamId, action.userId);
    } else if (action.type === 'promote' || action.type === 'demote') {
      const role = action.type === 'promote' ? 'Admin' : 'Member';
      await server.changeMemberRole(teamId, action.userId, role);
      if (action.userId === user.id) {
        updateData(teams => teams.map(team => team.id === teamId ? { ...team, role } : team));
      }
    }
  }

  return { state, reload, createTeam, updateTeam };
}
