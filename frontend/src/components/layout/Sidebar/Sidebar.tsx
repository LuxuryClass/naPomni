import { isAdmin } from '../../../utils/teamPermissions';
import { generatePath, Link, NavLink, useParams } from 'react-router-dom';
import { ROUTES } from '../../../routes';
import { IconJewelCrownRegular24 } from '@skbkontur/icons/IconJewelCrownRegular24';
import { IconPeople3Regular32 } from '@skbkontur/icons/IconPeople3Regular32';
import { IconPlusRegular16 } from '@skbkontur/icons/IconPlusRegular16';
import { IconSettingsGearRegular32 } from '@skbkontur/icons/IconSettingsGearRegular32';
import { IconUiMenuDots3HRegular20 } from '@skbkontur/icons/IconUiMenuDots3HRegular20';
import { ScrollContainer } from '@skbkontur/react-ui';
import type { Team, UserProfile } from '../../../types';
import { TeamIcon } from '../../teams/TeamIcon';
import s from './Sidebar.module.css';

interface Props {
  teams: Team[];
  reminderCountsByTeam: ReadonlyMap<string, number>;
  user: UserProfile;
  onCreateTeam: () => void;
}

function TeamBadge({ team, size, isAdmin }: { team: Team; size: number; isAdmin: boolean }) {
  return (
    <span className={s.badge} style={{ background: team.color, width: size, height: size }}>
      <TeamIcon icon={team.icon} short={team.short} />
      {isAdmin && <IconJewelCrownRegular24 align="none" className={s.crown} />}
    </span>
  );
}

export function Sidebar({ teams, reminderCountsByTeam, user, onCreateTeam }: Props) {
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
        <IconPeople3Regular32 size={32} align="none" />
        <span>Все команды</span>
      </div>

      <div className={s.teamsScroll}>
        <ScrollContainer showScrollBar="never">
          <nav className={s.teams}>
            {teams.map(team => {
              const selected = team.id === teamId;
              const admin = isAdmin(team.role);
              const teamLabel = admin ? `${team.name}. Вы администратор команды` : team.name;
              const reminderCount = reminderCountsByTeam.get(team.id) ?? 0;

              return (
                <div key={team.id} className={s.teamRow}>
                <Link
                  to={selected ? ROUTES.main : generatePath(ROUTES.teamReminders, { teamId: team.id })}
                  aria-current={selected ? 'page' : undefined}
                  className={s.teamBtn}
                  aria-label={selected ? `${teamLabel}. Показать все напоминания` : `${teamLabel}. Напоминаний: ${reminderCount}`}
                >
                  <TeamBadge team={team} size={41} isAdmin={admin} />
                  <span className={s.teamName}>{team.name}</span>
                  <span className={s.teamCount} aria-hidden="true">
                    <span className={s.teamCountValue}>{reminderCount}</span>
                  </span>
                </Link>
                {selected && (
                  <Link className={s.teamEditor} to={generatePath(ROUTES.teamEditor, { teamId: team.id })}
                    aria-label={`Редактировать команду «${team.name}»`} title="Редактировать команду">
                    <IconUiMenuDots3HRegular20 align="none" />
                  </Link>
                )}
                </div>
              );
            })}
            <button type="button" className={s.createTeam} onClick={onCreateTeam} aria-haspopup="dialog">
              <IconPlusRegular16 align="none" /> Создать команду
            </button>
          </nav>
        </ScrollContainer>
      </div>

      <NavLink className={s.row} to={ROUTES.settings}>
        <span className={s.iconSlot} aria-hidden="true">
          <IconSettingsGearRegular32 size={40} align="none"/>
        </span>
        <span>Настройки</span>
      </NavLink>

      <div className={s.userInfo}>
        <span className={s.avatar} aria-hidden="true">{initials}</span>
        <span className={s.userMeta}>
          <b>{user.name}</b>
          <small>{user.email}</small>
        </span>
      </div>
    </aside>
  );
}
