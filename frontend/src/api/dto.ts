import type { DeliveryStatus, MemberRole, RepeatUnit, TeamIconName } from '../types';

export interface UserDto {
  id: string;
  email: string;
  firstName?: string | null;
  lastName?: string | null;
}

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
  lastDelivery: {
    deliveryId: string;
    channelTargetId: string;
    status: DeliveryStatus;
    scheduledAt: string;
    deliveredAt: string | null;
    lastError: string | null;
  } | null;
}

export interface ReminderOccurrenceDto extends ReminderDto {
  occurrenceDate: string;
  scheduledAt: string;
  status: 'Pending' | 'Completed' | 'Overdue';
  completedAt: string | null;
}
