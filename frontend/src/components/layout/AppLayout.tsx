import { useMemo, useRef, useState } from 'react';
import { generatePath, Link, Outlet, useMatch, useNavigate, useOutletContext, useParams } from 'react-router-dom';
import { Button, Toast } from '@skbkontur/react-ui';
import { errorMessage } from '../../api/client';
import { useTeams } from '../../hooks/useTeams';
import { useReminders } from '../../hooks/useReminders';
import { ROUTES } from '../../routes';
import type { Team, UserProfile } from '../../types';
import { TeamFormModal } from '../teams/TeamFormModal';
import { Sidebar } from './Sidebar/Sidebar';
import s from './AppLayout.module.css';

export type ReminderView = 'active' | 'archive';
const emptyTeams: Team[] = [];

interface LayoutContext {
  user: UserProfile;
  teams: Team[];
  updateTeam: ReturnType<typeof useTeams>['updateTeam'];
  reloadTeams: () => void;
  reminders: ReturnType<typeof useReminders>;
  show: (text: string) => void;
  query: string;
  setQuery: (query: string) => void;
  view: ReminderView;
  setView: (view: ReminderView) => void;
}

export function useAppLayout() {
  const context = useOutletContext<LayoutContext>();
  const { teamId } = useParams();
  const activeTeam = context.teams.find(team => team.id === teamId);
  return { ...context, activeTeam };
}

export function AppLayout() {
  const user = useOutletContext<UserProfile>();
  const navigate = useNavigate();
  const settings = useMatch(ROUTES.settings);
  const { teamId } = useParams();
  const { state, reload, createTeam, updateTeam } = useTeams(user);
  const teams = !state.loading && state.ok ? state.data : emptyTeams;
  const reminders = useReminders(teams);
  const [creatingTeam, setCreatingTeam] = useState(false);
  const toast = useRef<Toast>(null);
  const [query, setQuery] = useState('');
  const [view, setView] = useState<ReminderView>('active');
  const show = (text: string) => toast.current?.push(text, { showTime: 4000 });

  const reminderCountsByTeam = useMemo(() => {
    const counts = new Map<string, number>();
    const counted = new Set<string>();
    for (const reminder of reminders.items) {
      if (counted.has(reminder.reminderId)) continue;
      counted.add(reminder.reminderId);
      counts.set(reminder.teamId, (counts.get(reminder.teamId) ?? 0) + 1);
    }
    return counts;
  }, [reminders.items]);

  const context: LayoutContext = { user, teams, updateTeam, reloadTeams: reload, reminders, show, query, setQuery, view, setView };

  return (
    <div className={s.app} data-modal-open={creatingTeam}>
      <Sidebar teams={teams} user={user} reminderCountsByTeam={reminderCountsByTeam}
        onCreateTeam={!state.loading && state.ok ? () => setCreatingTeam(true) : undefined} />
      <main className={s.content}>
        {settings ? <Outlet context={context} /> : state.loading ? <p>Загружаем команды…</p> : !state.ok ? (
          <p role="alert">{errorMessage(state.error, 'Не удалось загрузить команды.')} <Button onClick={reload}>Повторить</Button></p>
        ) : teamId && !teams.some(team => team.id === teamId) ? (
          <><h1>Команда не найдена</h1><Link to={ROUTES.main}>Все напоминания</Link></>
        ) : <Outlet context={context} />}
      </main>
      {creatingTeam && (
        <TeamFormModal
          onClose={() => setCreatingTeam(false)}
          onSave={async draft => {
            const team = await createTeam(draft);
            setCreatingTeam(false);
            setQuery('');
            setView('active');
            navigate(generatePath(ROUTES.teamReminders, { teamId: team.id }));
            show('Команда создана');
          }}
        />
      )}
      <Toast ref={toast} />
    </div>
  );
}
