import type { ChannelTarget, LastDelivery, ReminderOccurrence, MemberRole, RepeatUnit, TeamIconName } from '../types';

export interface ChannelTargetDto extends ChannelTarget {
  chatLink: string | null;
}

interface ChannelBindingBase {
  bindingId: string;
  kind: 'Connect' | 'Replace' | 'Reconnect';
  expiresAt: string;
}

export interface ChannelBindingDto extends ChannelBindingBase {
  link: string;
}

export interface ChannelBindingStatusDto extends ChannelBindingBase {
  targetId: string | null;
  status: 'Pending' | 'Completed' | 'Cancelled' | 'Expired' | 'Failed';
  errorMessage: string | null;
}

export interface DeactivationPreviewDto {
  canDeactivate: boolean;
  blockedTeams: { teamId: string; teamName: string }[];
  administratorTransfers: { teamId: string; teamName: string; newAdministrator: UserDto }[];
}

export interface UserDto {
  id: string;
  email: string;
  firstName?: string | null;
  lastName?: string | null;
}

export type TeamInviteDto = { teamId: string } & (
  | { status: 'Active'; token: string; expiresAt: string }
  | { status: 'Expired' | 'None'; token: null; expiresAt: string | null }
);

export interface TeamDto {
  teamId: string;
  name: string;
  role: MemberRole;
  color?: string | null;
  icon?: TeamIconName | null;
}

export interface ApiErrorDto {
  code?: string;
  message?: string;
  errors?: Record<string, string[]>;
}

export interface ReminderDto {
  reminderId: string;
  teamId: string;
  authorId: string;
  authorFirstName: string | null;
  authorLastName: string | null;
  authorEmail: string | null;
  title: string;
  description: string | null;
  startLocal: string;
  timeZoneId: string;
  repeatUnit: RepeatUnit | null;
  repeatEvery: number | null;
  nextFireAt: string | null;
  createdAt: string;
  version: number;
  lastDelivery: LastDelivery | null;
}

export interface ReminderOccurrenceDto extends ReminderDto {
  occurrenceDate: string;
  scheduledAt: string;
  status: ReminderOccurrence['status'];
  completedAt: string | null;
}
