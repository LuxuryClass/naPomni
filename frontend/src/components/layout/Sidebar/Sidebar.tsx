import { generatePath, Link, useParams } from 'react-router-dom';
import { ROUTES } from '../../../routes';
import { Add, MenuDots, Settings, People } from '@skbkontur/react-icons';
import { ScrollContainer } from '@skbkontur/react-ui';
import type { Team, UserProfile } from '../../../types';
import s from './Sidebar.module.css';

interface Props {
  teams: Team[];
  reminderCountsByTeam: ReadonlyMap<string, number>;
  user: UserProfile;
  onProfile: () => void;
  onCreateTeam: () => void;
}

function TeamBadge({ team, size }: { team: Team; size: number }) {
  return (
    <span className={s.badge} style={{ background: team.color, width: size, height: size }}>
      {team.short}
    </span>
  );
}

export function Sidebar({ teams, reminderCountsByTeam, user, onProfile, onCreateTeam }: Props) {
  const { teamId } = useParams();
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
        <People size={28}  />
        <span>Все команды</span>
      </div>

      <div className={s.teamsScroll}>
        <ScrollContainer showScrollBar="never">
          <nav className={s.teams}>
            {teams.map(team => {
              const selected = team.id === teamId;
              const reminderCount = reminderCountsByTeam.get(team.id) ?? 0;

              return (
                <div key={team.id} className={s.teamRow}>
                <Link
                  to={selected ? ROUTES.main : generatePath(ROUTES.teamReminders, { teamId: team.id })}
                  aria-current={selected ? 'page' : undefined}
                  className={s.teamBtn}
                  aria-label={selected ? `${team.name}. Показать все напоминания` : `${team.name}. Напоминаний: ${reminderCount}`}
                >
                  <TeamBadge team={team} size={41} />
                  <span className={s.teamName}>{team.name}</span>
                  <span className={s.teamCount} aria-hidden="true">
                    <span className={s.teamCountValue}>{reminderCount}</span>
                  </span>
                </Link>
                {selected && (
                  <Link className={s.teamEditor} to={generatePath(ROUTES.teamEditor, { teamId: team.id })}
                    aria-label={`Редактировать команду «${team.name}»`} title="Редактировать команду">
                    <MenuDots size={20} />
                  </Link>
                )}
                </div>
              );
            })}
            <button type="button" className={s.createTeam} onClick={onCreateTeam} aria-haspopup="dialog">
              <Add size={16} /> Создать команду
            </button>
          </nav>
        </ScrollContainer>
      </div>

      <button type="button" className={s.row} onClick={onProfile}>
        <span className={s.iconSlot} aria-hidden="true">
          <Settings size={40}  />
        </span>
        <span>Настройки</span>
      </button>

      <Link to={ROUTES.profile} className={s.userBtn} title={user.name}>
        <span className={s.avatar} aria-hidden="true">{initials}</span>
        <span className={s.userMeta}>
          <b>{user.name}</b>
          <small>{user.email}</small>
        </span>
      </Link>
    </aside>
  );
}
