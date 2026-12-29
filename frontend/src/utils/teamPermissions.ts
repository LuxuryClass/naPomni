import type { MemberRole, Team, TeamAction, TeamMember } from '../types';

export function isAdmin(role: MemberRole | undefined) {
  return role === 'Admin';
}

export function teamPermissions(team?: Team) {
  const admin = isAdmin(team?.role);
  const member = admin || team?.role === 'Member';
  return {
    edit: admin,
    delete: admin,
    invite: admin,
    manageChannels: admin,
    manageMembers: admin,
    view: member,
    createReminder: member,
    editReminder: member,
    deleteReminder: member,
  };
}

export type TeamPermission = keyof ReturnType<typeof teamPermissions>;

// Перед выходом, понижением или исключением проверяем, кто останется администратором.
export function teamActionGuard(team: Team, members: TeamMember[], userId: string) {
  const rights = teamPermissions(team);
  const adminOnly = 'Действие доступно только администратору.';
  const needsAdmin = 'Сначала назначьте другого администратора.';
  const memberIds = new Set(members.map(m => m.userId));
  const admins = new Set(members.filter(m => isAdmin(m.role)).map(m => m.userId));
  const hasOtherAdmin = (id: string) => admins.size > 1 || (admins.size === 1 && !admins.has(id));

  return function actionError(action: TeamAction) {
    switch (action.type) {
      case 'edit':
      case 'delete':
        return rights[action.type] ? null : adminOnly;
      case 'leave':
        return hasOtherAdmin(userId) ? null : needsAdmin;
      case 'promote':
      case 'demote':
      case 'exclude': {
        if (!rights.manageMembers) return adminOnly;
        if (!memberIds.has(action.userId) || (action.userId === userId && action.type === 'exclude')) return 'Участник недоступен.';
        if (action.type !== 'promote' && !hasOtherAdmin(action.userId)) return needsAdmin;
        return null;
      }
    }
  };
}
