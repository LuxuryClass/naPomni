import { teamInitials } from '../utils/teamInitials';
import { DEMO_ADMIN, DEMO_ADMIN_TEAM_IDS, DEMO_TEAMS } from '../mocks';
import type { Team, TeamDraft, UserProfile } from '../types';

const storageKey = (userId: string) => 'napomni.demo.teams.' + userId;

function readTeams(userId: string): Team[] {
  const stored = localStorage.getItem(storageKey(userId));
  if (!stored) return [];
  const teams = JSON.parse(stored);
  if (!Array.isArray(teams) || !teams.every(team => team && typeof team.id === 'string'
    && typeof team.name === 'string' && typeof team.short === 'string' && typeof team.color === 'string')) {
    throw new Error('Не удалось прочитать команды');
  }
  return teams;
}

export function fetchTeams(user: UserProfile): Team[] {
  const demo = DEMO_TEAMS.map((team): Team => ({
    ...team,
    role: user.email === DEMO_ADMIN.email && DEMO_ADMIN_TEAM_IDS.includes(team.id) ? 'Admin' : 'Member',
  }));
  try {
    return [...demo, ...readTeams(user.id)];
  } catch (error) {
    console.error('Не удалось загрузить локальные команды', error);
    return demo;
  }
}

export function createTeam(userId: string, draft: TeamDraft): Team {
  const name = draft.name.trim();
  if (!name || name.length > 100 || /\p{Cc}/u.test(name)) {
    throw new Error('Укажите название команды длиной от 1 до 100 символов.');
  }
  const short = teamInitials(name);
  const team: Team = { ...draft, name, short, id: crypto.randomUUID(), role: 'Admin' };
  const teams = readTeams(userId);
  localStorage.setItem(storageKey(userId), JSON.stringify([...teams, team]));
  return team;
}
