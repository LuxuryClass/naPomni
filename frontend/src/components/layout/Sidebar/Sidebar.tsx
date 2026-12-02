import { Settings, People } from '@skbkontur/react-icons';
import type { Team, UserProfile } from '../../../types';
import s from './Sidebar.module.css';

interface Props {
  teams: Team[];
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

export function Sidebar({ teams, activeTeamId, onSelectTeam, user, onProfile }: Props) {
  const topTeams = teams.slice(0, 5);
  const select = (id: string) => onSelectTeam(activeTeamId === id ? null : id);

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

      <nav className={s.teams}>

        {teams.map(team => {
          const active = activeTeamId === team.id;
          const btn = (
            <button
              className={`${s.teamBtn}${active ? ` ${s.active}` : ''}`}
              onClick={() => select(team.id)}
            >
              <TeamBadge team={team} size={41} />
              <span className={s.teamName}>{team.name}</span>
            </button>
          );

          return (
            <div key={team.id} className={s.teamWrap}>{btn}</div>
          );
        })}
      </nav>

      <div className={s.spacer} />

      <button className={s.row} onClick={onProfile} title="Настройки профиля">
        <span className={s.iconSlot}>
          <Settings size={18} />
        </span>
        <span className={s.rowLabel}>Настройки профиля</span>
      </button>

      <button className={s.userBtn} onClick={onProfile} title={user.name}>
        <span className={s.avatar}>{user.id}</span>
        <span className={s.userMeta}>
          <b>{user.name}</b>
          <small>{user.email}</small>
        </span>
      </button>
    </aside>
  );
}
