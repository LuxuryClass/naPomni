import { useEffect, useState } from 'react';
import * as api from '../api/teams';
import type { TeamAction, TeamDraft, UserProfile } from '../types';

export function useTeams(user: UserProfile) {
  const [teams, setTeams] = useState(() => api.fetchTeams(user));

  useEffect(() => {
    const refresh = (event: StorageEvent) => {
      if (event.key === 'napomni.demo.sharedTeams') setTeams(api.fetchTeams(user));
    };
    window.addEventListener('storage', refresh);
    return () => window.removeEventListener('storage', refresh);
  }, [user]);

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
