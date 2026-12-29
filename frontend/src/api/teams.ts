import { isAdmin, teamActionGuard, teamPermissions, type TeamPermission } from '../utils/teamPermissions';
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

export function fetchTeams(user: UserProfile, strict = false): Team[] {
  const teams = new Map(demoTeams(user).map(team => [team.id, team]));
  try {
    for (const team of readTeams(user.id)) {
      if (team.hidden) teams.delete(team.id);
      else teams.set(team.id, team);
    }
    // После выпуска приглашения состав команды общий для локальных аккаунтов.
    for (const shared of readShared()) {
      const member = shared.members.find(m => m.userId === user.id);
      if (shared.hidden || shared.removed.includes(user.id)) teams.delete(shared.id);
      else if (member) {
        const { id, name, short, icon, color, members } = shared;
        teams.set(id, { id, name, short, icon, color, members, role: member.role });
      }
    }
  } catch (error) {
    if (strict) throw error;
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
  const lead = adminEmail === user.email && !isAdmin(team.role) ? 'manager@example.org' : adminEmail;
  const members: TeamMember[] = [
    { userId: 'demo-lead', email: lead, role: 'Admin' },
    { userId: 'demo-ivan', email: 'ivan@example.org', role: 'Member' },
    { userId: 'demo-anna', email: 'anna@example.org', role: 'Member' },
  ];
  return [self, ...members.filter(member => member.email !== user.email)];
}

export function applyTeamAction(user: UserProfile, teamId: string, action: TeamAction) {
  const stored = readTeams(user.id);
  const team: StoredTeam | undefined = fetchTeams(user).find(item => item.id === teamId);
  if (!team || team.hidden) throw new Error('Команда не найдена.');
  const members = teamMembers(user, team);
  const checkAction = teamActionGuard(team, members, user.id);
  const error = checkAction(action);
  if (error) throw new Error(error);
  const next = { ...team, members };
  if (action.type === 'edit') {
    Object.assign(next, teamFields(action.draft));
  } else if (action.type === 'delete' || action.type === 'leave') {
    next.hidden = true;
  } else if ('userId' in action) {
    if (action.type === 'exclude') {
      next.members = next.members.filter(m => m.userId !== action.userId);
    } else {
      const role = action.type === 'promote' ? 'Admin' : 'Member';
      next.members = members.map(m => m.userId === action.userId ? { ...m, role } : m);
      if (action.userId === user.id) next.role = role;
    }
  }
  const shared = readShared().find(item => item.id === teamId);
  if (shared && shared.members.some(m => m.userId === user.id)) {
    if (action.type === 'leave') {
      next.members = next.members.filter(m => m.userId !== user.id);
      next.hidden = false;
      shared.removed.push(user.id);
    }
    if (action.type === 'exclude') shared.removed.push(action.userId);
    saveShared({ ...shared, ...next });
    return;
  }
  const updated = stored.filter(item => item.id !== teamId);
  if (!next.hidden || DEMO_TEAMS.some(item => item.id === teamId)) updated.push(next);
  localStorage.setItem(storageKey(user.id), JSON.stringify(updated));
}

const sharedKey = 'napomni.demo.sharedTeams';
export interface Invite {
  token: string;
  expiresAt: number;
}

type SharedTeam = StoredTeam & {
  members: TeamMember[];
  removed: string[];
  invite: Invite;
};

function readShared(): SharedTeam[] {
  return JSON.parse(localStorage.getItem(sharedKey) ?? '[]');
}

function saveShared(team: SharedTeam) {
  const others = readShared().filter(item => item.id !== team.id);
  localStorage.setItem(sharedKey, JSON.stringify([...others, team]));
}

export function getDeactivationPlan(user: UserProfile) {
  const blocked: Team[] = [];
  const transfers: { teamId: string; name: string; successor: TeamMember }[] = [];
  for (const team of fetchTeams(user, true)) {
    const others = teamMembers(user, team).filter(member => member.userId !== user.id);
    if (others.some(member => isAdmin(member.role))) continue;
    // В деморежиме joinTeam добавляет участников в порядке вступления.
    if (!others.length) blocked.push(team);
    else if (isAdmin(team.role)) transfers.push({ teamId: team.id, name: team.name, successor: others[0] });
  }
  return { userId: user.id, blocked, transfers };
}

export type DeactivationPlan = ReturnType<typeof getDeactivationPlan>;

export function leaveSharedTeams(user: UserProfile, plan: DeactivationPlan) {
  const shared = readShared();
  let changed = false;
  for (const team of shared) {
    if (team.hidden || !team.members.some(member => member.userId === user.id)) continue;
    changed = true;
    const transfer = plan.transfers.find(item => item.teamId === team.id);
    team.members = team.members.filter(member => member.userId !== user.id);
    team.removed.push(user.id);
    for (const member of team.members) {
      if (member.userId === transfer?.successor.userId) member.role = 'Admin';
    }
    if (!team.members.some(member => isAdmin(member.role))) throw new Error('В команде должен остаться администратор.');
  }
  if (changed) localStorage.setItem(sharedKey, JSON.stringify(shared));
}

export function requireTeamPermission(user: UserProfile | null, teamId: string, permission: TeamPermission) {
  if (!user) throw new Error('Войдите в аккаунт.');
  const team = fetchTeams(user).find(item => item.id === teamId);
  if (!team) throw new Error('Команда недоступна.');
  if (!teamPermissions(team)[permission]) throw new Error('Доступно только администратору команды.');
  return team;
}

export function getInvite(user: UserProfile, teamId: string, renew = false): Invite {
  const team = requireTeamPermission(user, teamId, 'invite');
  const existing = readShared().find(item => item.id === teamId);
  if (!renew && existing && existing.invite.expiresAt > Date.now()) return existing.invite;
  const invite = { token: crypto.randomUUID(), expiresAt: Date.now() + 7 * 86400000 };
  saveShared({ ...team, members: teamMembers(user, team), removed: existing?.removed ?? [], invite });
  return invite;
}

function resolveInvite(token: string) {
  return readShared().find(team => !team.hidden && team.invite.token === token && team.invite.expiresAt > Date.now());
}

export function previewInvite(token: string) {
  const team = resolveInvite(token);
  return team && { id: team.id, name: team.name };
}

export function joinTeam(user: UserProfile, token: string) {
  const team = resolveInvite(token);
  if (!team) throw new Error('Ссылка устарела. Попросите администратора прислать новую.');
  if (!team.members.some(m => m.userId === user.id)) {
    team.members = team.members.filter(m => m.email !== user.email);
    team.members.push({ userId: user.id, email: user.email, role: 'Member' });
    team.removed = team.removed.filter(id => id !== user.id);
    saveShared(team);
  }
  return team.id;
}
