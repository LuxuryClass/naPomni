import { Settings, People } from '@skbkontur/react-icons';
import { ScrollContainer } from '@skbkontur/react-ui';
import type { Team, UserProfile } from '../../../types';
import s from './Sidebar.module.css';

interface Props {
  teams: Team[];
  reminderCountsByTeam: ReadonlyMap<string, number>;
  activeTeamId: string | null;
  onSelectTeam: (id: string | null) => void;
  user: UserProfile;
  onProfile: () => void;
}

function TeamBadge({ team, size }: { team: Team; size: number }) {
  return (
    <span className={s.badge} style={{ background: team.color, width: size, height: size, fontSize: size * 0.38 }}>
      {team.short}
    </span>
  );
}

export function Sidebar({ teams, reminderCountsByTeam, activeTeamId, onSelectTeam, user, onProfile }: Props) {
  const select = (id: string) => onSelectTeam(activeTeamId === id ? null : id);
  const initials = user.name.trim().split(/\s+/)
    .slice(0, 2)
    .map(word => word.charAt(0))
    .join('')
    .toUpperCase();

  return (
    <aside className={s.sidebar}>
      <div className={s.appHeader}>
        <span className={s.appName}>
          Контур{' '}<span className={s.appNameAccent}>Напоминания</span>
        </span>
      </div>

      <div className={s.caption}>
        <span aria-hidden="true">
          <People size={46} />
        </span>
        <span>Все команды</span>
      </div>

      <div className={s.teamsScroll}>
        <ScrollContainer showScrollBar="hover">
          <nav className={s.teams}>
            {teams.map(team => {
              const active = activeTeamId === team.id;
              const reminderCount = reminderCountsByTeam.get(team.id) ?? 0;

              return (
                <button
                  key={team.id}
                  type="button"
                  className={`${s.teamBtn}${active ? ` ${s.active}` : ''}`}
                  aria-label={`${team.name}. Напоминаний: ${reminderCount}`}
                  aria-pressed={active}
                  onClick={() => select(team.id)}
                >
                  <TeamBadge team={team} size={41} />
                  <span className={s.teamName}>{team.name}</span>
                  <span className={s.teamCount} aria-hidden="true">
                    <span className={s.teamCountValue}>{reminderCount}</span>
                  </span>
                </button>
              );
            })}
          </nav>
        </ScrollContainer>
      </div>

      <button type="button" className={s.row} onClick={onProfile}>
        <span className={s.iconSlot} aria-hidden="true">
          <Settings size={36} />
        </span>
        <span>Настройки</span>
      </button>

      <button type="button" className={s.userBtn} onClick={onProfile} title={user.name}>
        <span className={s.avatar} aria-hidden="true">{initials}</span>
        <span className={s.userMeta}>
          <b>{user.name}</b>
          <small>{user.email}</small>
        </span>
      </button>
    </aside>
  );
}
