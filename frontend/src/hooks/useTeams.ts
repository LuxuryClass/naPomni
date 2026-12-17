import { useState } from 'react';
import * as api from '../api/teams';
import type { TeamAction, TeamDraft, UserProfile } from '../types';

export function useTeams(user: UserProfile) {
  const [teams, setTeams] = useState(() => api.fetchTeams(user));

  function createTeam(draft: TeamDraft) {
    const team = api.createTeam(user.id, draft);
    setTeams(previous => [...previous, team]);
    return team;
  }

  function updateTeam(teamId: string, action: TeamAction) {
    api.applyTeamAction(user, teamId, action);
    setTeams(api.fetchTeams(user));
  }

  return { teams, createTeam, updateTeam };
}
