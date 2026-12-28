import type { MemberRole, Team, TeamIconName, UserProfile } from '../types';
import { teamInitials } from '../utils/teamInitials';

export interface UserDto {
  id: string;
  email: string;
  displayName?: string | null;
}

export interface TeamDto {
  teamId: string;
  name: string;
  role: MemberRole;
  color?: string;
  icon?: TeamIconName | null;
}

export function mapUser(dto: UserDto): UserProfile {
  return {
    id: dto.id,
    email: dto.email,
    name: dto.displayName?.trim() || dto.email,
    lastName: '',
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
