import { teamInitials } from '../utils/teamInitials';
import { DEMO_ADMIN, DEMO_ADMIN_TEAM_IDS, DEMO_TEAMS } from '../mocks';
import type { Team, TeamAction, TeamDraft, TeamMember, UserProfile } from '../types';

const storageKey = (userId: string) => 'napomni.demo.teams.' + userId;
type StoredTeam = Team & { members?: TeamMember[]; hidden?: boolean };

function readTeams(userId: string): StoredTeam[] {
  const stored = localStorage.getItem(storageKey(userId));
  if (!stored) return [];
  const teams = JSON.parse(stored);
  if (!Array.isArray(teams) || !teams.every(team => team && typeof team.id === 'string'
    && typeof team.name === 'string' && typeof team.short === 'string' && typeof team.color === 'string')) {
    throw new Error('Не удалось прочитать команды');
  }
  return teams;
}

function demoTeams(user: UserProfile): StoredTeam[] {
  return DEMO_TEAMS.map(team => ({
    ...team,
    role: user.email === DEMO_ADMIN.email && DEMO_ADMIN_TEAM_IDS.includes(team.id) ? 'Admin' : 'Member',
  }));
}

export function fetchTeams(user: UserProfile): Team[] {
  const teams = new Map(demoTeams(user).map(team => [team.id, team]));
  try {
    for (const team of readTeams(user.id)) {
      if (team.hidden) teams.delete(team.id);
      else teams.set(team.id, team);
    }
  } catch (error) {
    console.error('Не удалось загрузить локальные команды', error);
  }
  return [...teams.values()];
}

function teamFields(draft: TeamDraft) {
  const name = draft.name.trim();
  if (!name || name.length > 100 || /\p{Cc}/u.test(name)) {
    throw new Error('Укажите название команды длиной от 1 до 100 символов.');
  }
  return { name, short: teamInitials(name), color: draft.color, icon: draft.icon };
}

export function createTeam(userId: string, draft: TeamDraft): Team {
  const team: Team = { ...teamFields(draft), id: crypto.randomUUID(), role: 'Admin' };
  const teams = readTeams(userId);
  localStorage.setItem(storageKey(userId), JSON.stringify([...teams, team]));
  return team;
}

export function teamMembers(user: UserProfile, team: StoredTeam): TeamMember[] {
  if (team.members) return team.members;
  const self = { userId: user.id, email: user.email, role: team.role };
  if (!DEMO_TEAMS.some(item => item.id === team.id)) return [self];

  const adminEmail = DEMO_ADMIN_TEAM_IDS.includes(team.id) ? DEMO_ADMIN.email : 'lead@example.org';
  const lead = adminEmail === user.email && team.role !== 'Admin' ? 'manager@example.org' : adminEmail;
  const members: TeamMember[] = [
    { userId: 'demo-lead', email: lead, role: 'Admin' },
    { userId: 'demo-ivan', email: 'ivan@example.org', role: 'Member' },
    { userId: 'demo-anna', email: 'anna@example.org', role: 'Member' },
  ];
  return [self, ...members.filter(member => member.email !== user.email)];
}

export function applyTeamAction(user: UserProfile, teamId: string, action: TeamAction) {
  const stored = readTeams(user.id);
  const team = [...stored, ...demoTeams(user)].find(item => item.id === teamId);
  if (!team || team.hidden) throw new Error('Команда не найдена.');
  if (action.type !== 'leave' && team.role !== 'Admin') {
    throw new Error('Действие доступно только администратору.');
  }
  const next = { ...team, members: teamMembers(user, team) };
  if (action.type === 'edit') {
    Object.assign(next, teamFields(action.draft));
  } else if (action.type === 'delete' || action.type === 'leave') {
    if (action.type === 'leave' && !next.members.some(m => m.role === 'Admin' && m.userId !== user.id)) {
      throw new Error('Сначала назначьте другого администратора.');
    }
    next.hidden = true;
  } else if ('userId' in action) {
    const target = next.members.find(m => m.userId === action.userId);
    if (!target || (target.userId === user.id && action.type === 'exclude')) {
      throw new Error('Участник недоступен.');
    }
    if (action.type === 'exclude') {
      next.members = next.members.filter(m => m !== target);
    } else {
      target.role = action.type === 'promote' ? 'Admin' : 'Member';
      if (target.userId === user.id) next.role = target.role;
    }
    if (!next.members.some(m => m.role === 'Admin')) {
      throw new Error('Сначала назначьте другого администратора.');
    }
  }
  const updated = stored.filter(item => item.id !== teamId);
  if (!next.hidden || DEMO_TEAMS.some(item => item.id === teamId)) updated.push(next);
  localStorage.setItem(storageKey(user.id), JSON.stringify(updated));
}
