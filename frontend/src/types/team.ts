import type { MemberRole } from './enums';

export type TeamIconName = 'rocket' | 'code' | 'star' | 'briefcase' | 'heart';

export interface TeamDraft {
  name: string;
  color: string;
  icon?: TeamIconName;
}

export interface Team extends TeamDraft {
  id: string;
  short: string;
  role: MemberRole;
}

export interface TeamMember {
  userId: string;
  email: string;
  role: MemberRole;
}

export type TeamAction =
  | { type: 'edit'; draft: TeamDraft }
  | { type: 'promote' | 'demote' | 'exclude'; userId: string }
  | { type: 'leave' | 'delete' };
