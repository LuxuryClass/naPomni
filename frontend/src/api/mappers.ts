import type { Team, UserProfile } from '../types';
import { occurrenceKey, type Reminder, type ReminderOccurrence } from '../types/reminder';
import type { ReminderDto, ReminderOccurrenceDto, TeamDto, UserDto } from './dto';
import { teamInitials } from '../utils/teamInitials';

export function mapUser(dto: UserDto): UserProfile {
  return {
    id: dto.id,
    email: dto.email,
    name: dto.firstName?.trim() || dto.email.split('@')[0],
    lastName: dto.lastName?.trim() ?? '',
  };
}

export function mapTeam(dto: TeamDto): Team {
  return {
    id: dto.teamId,
    name: dto.name,
    short: teamInitials(dto.name),
    role: dto.role,
    color: dto.color ?? 'var(--team-blue)',
    icon: dto.icon ?? undefined,
  };
}

export function mapReminder(dto: ReminderDto): Reminder {
  return {
    reminderId: dto.reminderId,
    teamId: dto.teamId,
    title: dto.title,
    description: dto.description ?? '',
    startLocal: dto.startLocal,
    timeZoneId: dto.timeZoneId,
    repeatUnit: dto.repeatUnit,
    repeatEvery: dto.repeatEvery,
    version: dto.version,
    nextFireAt: dto.nextFireAt,
    authorName: [dto.authorLastName, dto.authorFirstName].filter(Boolean).join(' ') || dto.authorEmail || undefined,
  };
}

export function mapOccurrence(dto: ReminderOccurrenceDto): ReminderOccurrence {
  return {
    ...mapReminder(dto),
    id: occurrenceKey(dto.reminderId, dto.occurrenceDate),
    occurrenceDate: dto.occurrenceDate,
    scheduledAt: dto.scheduledAt,
    status: dto.status,
    completedAt: dto.completedAt,
    lastDelivery: dto.lastDelivery,
  };
}
