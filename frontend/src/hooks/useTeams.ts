import { useState } from 'react';
import * as api from '../api/teams';
import type { TeamDraft, UserProfile } from '../types';

export function useTeams(user: UserProfile) {
  const [teams, setTeams] = useState(() => api.fetchTeams(user));

  function createTeam(draft: TeamDraft) {
    const team = api.createTeam(user.id, draft);
    setTeams(previous => [...previous, team]);
    return team;
  }

  return { teams, createTeam };
}
