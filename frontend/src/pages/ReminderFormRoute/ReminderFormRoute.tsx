import { Modal } from '@skbkontur/react-ui';
import { generatePath, Link, useLocation, useNavigate, useOutletContext, useParams } from 'react-router-dom';
import { ReminderFormModal } from '../../components/reminders/ReminderFormModal/ReminderFormModal';
import { TEAMS } from '../../mocks';
import { ROUTES } from '../../routes';
import type { Reminder, ReminderDraft } from '../../types';

interface ReminderListContext {
  items: Reminder[];
  loading: boolean;
  error: string | null;
  handleSubmit: (draft: ReminderDraft, editing?: Reminder) => Promise<void>;
}

export function ReminderFormRoute() {
  const { teamId, id } = useParams();
  const { items, loading, error, handleSubmit } = useOutletContext<ReminderListContext>();
  const location = useLocation();
  const navigate = useNavigate();
  const list = teamId ? generatePath(ROUTES.teamReminders, { teamId }) : ROUTES.main;
  const editing = id ? items.find(item => item.id === id && item.teamId === teamId) : undefined;

  if (id && (loading || error)) return null;
  if (id && !editing) {
    return <section role="alertdialog" aria-label="Напоминание не найдено"><Modal onClose={close}>
      <Modal.Header>Напоминание не найдено</Modal.Header>
      <Modal.Body><Link to={list} replace>К списку напоминаний</Link></Modal.Body>
    </Modal></section>;
  }

  function close() {
    if (location.state?.fromList) navigate(-1);
    else navigate(list, { replace: true });
  }

  return (
    <ReminderFormModal
      key={location.pathname}
      teams={TEAMS}
      initial={editing ?? null}
      defaultTeamId={teamId}
      onClose={close}
      onSubmit={draft => handleSubmit(draft, editing)}
    />
  );
}
