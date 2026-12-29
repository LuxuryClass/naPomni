import { teamPermissions } from '../../../utils/teamPermissions';
import { ConfirmModal } from '../../ConfirmModal';
import { useId, useState } from 'react';
import { Button, Modal } from '@skbkontur/react-ui';
import { IconTrashCanRegular64 } from '@skbkontur/icons/IconTrashCanRegular64';
import type { ReminderOccurrence, Team } from '../../../types';
import { ReminderDate } from '../ReminderDate/ReminderDate';
import { ReminderStatus } from '../ReminderStatus/ReminderStatus';
import { TeamLabel } from '../../teams/TeamLabel/TeamLabel';
import { ReminderDestinations } from '../../channels/ReminderDestinations/ReminderDestinations';
import { formatFull } from '../../../utils/date';
import { formatRepeat } from '../../../utils/repeat';
import s from './ReminderDetailsModal.module.css';

interface Props {
  reminder: ReminderOccurrence;
  team?: Team;
  onClose: () => void;
  onEdit: (reminder: ReminderOccurrence) => void;
  onComplete: (id: string) => Promise<void>;
  onDelete: (id: string) => Promise<void>;
}

export function ReminderDetailsModal({ reminder, team, onClose, onEdit, onComplete, onDelete }: Props) {
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [deleteError, setDeleteError] = useState('');
  const [saving, setSaving] = useState(false);
  const titleId = useId();
  const { deleteReminder: canDelete, editReminder: canEdit } = teamPermissions(team?.id === reminder.teamId ? team : undefined);
  if (canDelete && confirmDelete) {
    const back = () => {
      if (!saving) {
        setDeleteError('');
        setConfirmDelete(false);
      }
    };
    const deleteReminder = async () => {
      if (saving) return;
      setSaving(true);
      setDeleteError('');
      try {
        await onDelete(reminder.reminderId);
      } catch (reason) {
        setDeleteError(reason instanceof Error ? reason.message : 'Не удалось удалить напоминание.');
      } finally {
        setSaving(false);
      }
    };
    return (
      <ConfirmModal labelledBy={titleId} large width={700} busy={saving}
        confirmText="Удалить" onConfirm={deleteReminder} onCancel={back}>
        <div className={s.confirmContent}>
          <IconTrashCanRegular64 aria-hidden="true" />
          <h2 id={titleId}>Удалить напоминание?</h2>
          <p className={s.confirmMessage}>{reminder.repeatUnit
            ? `Удалить все повторения напоминания «${reminder.title}»?`
            : `Напоминание «${reminder.title}» будет удалено. Уверены, что хотите удалить это напоминание?`}</p>
          {deleteError && <p role="alert" className={s.error}>{deleteError}</p>}
        </div>
      </ConfirmModal>
    );
  }

  return (
    <Modal onClose={onClose} width="min(800px, 96vw)" aria-labelledby={titleId}>
      <Modal.Header>
        <div className={s.header}>
          <ReminderDate reminder={reminder} size="large" />
          <div className={s.summary}>
            <h2 id={titleId}>{reminder.title}</h2>
            <div className={s.metadata}>
              {team && ( <TeamLabel name={team.name} color={team.color} /> )}
            </div>
          </div>
          <div className={s.status}>
            <ReminderStatus reminder={reminder} size="large" onComplete={onComplete} />
          </div>
        </div>
      </Modal.Header>

      <Modal.Body>
        {reminder.description && <p className={s.description}>{reminder.description}</p>}
        <dl className={s.details}>
          <dt>Когда</dt><dd>{formatFull(reminder.scheduledAt)}</dd>
          <dt>Повтор</dt><dd>{formatRepeat(reminder)}</dd>
          {Boolean(reminder.repeatEvery && reminder.repeatUnit) && (
            <>
              <dt>Следующая дата</dt>
              <dd>{reminder.nextFireAt ? formatFull(reminder.nextFireAt) : '—'}</dd>
            </>
          )}
          <dt>Telegram-чат</dt><dd><ReminderDestinations teamId={reminder.teamId} /></dd>
          {reminder.lastDelivery?.deliveredAt && (
            <>
              <dt>Последний раз</dt>
              <dd>{formatFull(reminder.lastDelivery?.deliveredAt)}</dd>
            </>
          )}
          <dt>Автор</dt><dd>{reminder.authorName ?? '—'}</dd>
        </dl>
      </Modal.Body>

      <Modal.Footer>
        <div className={canDelete ? 'reminder-actions' : undefined}>
          {canEdit && <Button size="medium" className="reminder-primary" use="accent" onClick={() => onEdit(reminder)}>Редактировать</Button>}
          {canDelete && <Button size="medium" onClick={() => setConfirmDelete(true)}>Удалить</Button>}
        </div>
      </Modal.Footer>
    </Modal>
  );
}
