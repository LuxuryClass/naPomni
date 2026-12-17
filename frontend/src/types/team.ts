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
