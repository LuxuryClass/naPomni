import { useEffect, useMemo, useState } from 'react';
import { generatePath, Link, Outlet, useNavigate, useOutletContext, useParams } from 'react-router-dom';
import { Toast } from '@skbkontur/react-ui';
import { useTeams } from '../../hooks/useTeams';
import { useReminders } from '../../hooks/useReminders';
import { ROUTES } from '../../routes';
import type { UserProfile } from '../../types';
import { TeamFormModal } from '../teams/TeamFormModal';
import { Sidebar } from './Sidebar/Sidebar';
import s from './AppLayout.module.css';

export type ReminderView = 'active' | 'archive';

interface LayoutContext {
  user: UserProfile;
  teams: ReturnType<typeof useTeams>['teams'];
  updateTeam: ReturnType<typeof useTeams>['updateTeam'];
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
  const { teamId } = useParams();
  const { teams, createTeam, updateTeam } = useTeams(user);
  const reminders = useReminders();
  const [creatingTeam, setCreatingTeam] = useState(false);
  const [toast, setToast] = useState<{ id: number; text: string } | null>(null);
  const [query, setQuery] = useState('');
  const [view, setView] = useState<ReminderView>('active');
  const show = (text: string) => setToast({ id: Date.now(), text });

  useEffect(() => {
    if (!toast) return;
    const timer = setTimeout(() => setToast(null), 4000);
    return () => clearTimeout(timer);
  }, [toast]);

  const reminderCountsByTeam = useMemo(() => {
    const counts = new Map<string, number>();
    for (const reminder of reminders.items) {
      counts.set(reminder.teamId, (counts.get(reminder.teamId) ?? 0) + 1);
    }
    return counts;
  }, [reminders.items]);

  if (teamId && !teams.some(team => team.id === teamId)) {
    return <main className={s.content}><h1>Команда не найдена</h1><Link to={ROUTES.main}>Все напоминания</Link></main>;
  }

  const context: LayoutContext = { user, teams, updateTeam, reminders, show, query, setQuery, view, setView };

  return (
    <div className={s.app} data-modal-open={creatingTeam}>
      <Sidebar teams={teams} user={user} reminderCountsByTeam={reminderCountsByTeam}
        onCreateTeam={() => setCreatingTeam(true)} />
      <main className={s.content}>
        <Outlet context={context} />
      </main>
      {creatingTeam && (
        <TeamFormModal
          onClose={() => setCreatingTeam(false)}
          onSave={draft => {
            const team = createTeam(draft);
            setCreatingTeam(false);
            setQuery('');
            setView('active');
            navigate(generatePath(ROUTES.teamReminders, { teamId: team.id }));
            show('Команда создана');
          }}
        />
      )}
      {toast && (
        <Toast key={toast.id} onClose={() => setToast(null)}>
          {toast.text}
        </Toast>
      )}
    </div>
  );
}
