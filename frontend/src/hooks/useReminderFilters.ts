import { useMemo } from 'react';
import type { ReminderOccurrence, Team } from '../types';

export function useReminderFilters(items: ReminderOccurrence[], teams: Team[], teamId: string | undefined, query: string) {
  const teamsById = useMemo(() => new Map(teams.map(team => [team.id, team])), [teams]);
  const search = query.trim().toLowerCase();
  const visible = useMemo(() => items.filter(item =>
    teamsById.has(item.teamId) &&
    (!teamId || item.teamId === teamId) &&
    (!search || item.title.toLowerCase().includes(search) || item.description.toLowerCase().includes(search))
  ), [items, teamsById, teamId, search]);

  return { visible, teamsById, searching: Boolean(search) };
}
