import { occurrenceKey, type ReminderOccurrence, type Team, type UserProfile } from '../types';
import type { ReminderOccurrenceDto, TeamDto, UserDto } from './dto';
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

export function mapOccurrence(dto: ReminderOccurrenceDto): ReminderOccurrence {
  const { authorLastName, authorFirstName, authorEmail, description, ...item } = dto;
  return {
    ...item,
    id: occurrenceKey(dto.reminderId, dto.occurrenceDate),
    description: description ?? '',
    authorName: [authorLastName, authorFirstName].filter(Boolean).join(' ') || authorEmail || undefined,
  };
}
