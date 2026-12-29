import type { Team, UserProfile } from '../types';
import type { TeamDto, UserDto } from './dto';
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
