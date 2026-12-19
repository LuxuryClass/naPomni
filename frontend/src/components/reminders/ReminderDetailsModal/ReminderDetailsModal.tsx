import { useId, useState } from 'react';
import { Button, Modal } from '@skbkontur/react-ui';
import { IconTrashCanRegular64 } from '@skbkontur/icons/IconTrashCanRegular64';
import type { Reminder, Team } from '../../../types';
import { ReminderDate } from '../ReminderDate/ReminderDate';
import { ReminderStatus } from '../ReminderStatus/ReminderStatus';
import { TeamLabel } from '../../teams/TeamLabel/TeamLabel';
import { useChannels } from '../../../hooks/useChannels';
import { formatFull } from '../../../utils/date';
import { formatRepeat } from '../../../utils/repeat';
import s from './ReminderDetailsModal.module.css';

interface Props {
  reminder: Reminder;
  team?: Team;
  onClose: () => void;
  onEdit: (reminder: Reminder) => void;
  onComplete: (id: string) => Promise<void>;
  onDelete: (id: string) => Promise<void>;
}

export function ReminderDetailsModal({ reminder, team, onClose, onEdit, onComplete, onDelete }: Props) {
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [deleteError, setDeleteError] = useState('');
  const [saving, setSaving] = useState(false);
  const titleId = useId();
  const { items, loading, error } = useChannels(reminder.teamId);
  const chats = items.filter(chat => reminder.channelTargetIds?.includes(chat.channelTargetId));
  const canDelete = team?.id === reminder.teamId && team.role === 'Admin';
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
        await onDelete(reminder.id);
      } catch (reason) {
        setDeleteError(reason instanceof Error ? reason.message : 'Не удалось удалить напоминание.');
      } finally {
        setSaving(false);
      }
    };
    return (
      <Modal alignTop noClose mobileAppearance="top" disableClose={saving} onClose={back} width="min(700px, 96vw)" aria-labelledby={titleId}>
        <Modal.Body>
          <div className={s.confirmContent}>
            <IconTrashCanRegular64 aria-hidden="true" />
            <h2 id={titleId}>Удалить напоминание?</h2>
          <p className={s.confirmMessage}>Напоминание «{reminder.title}» будет удалено. Уверены, что хотите удалить это напоминание?</p>
          {deleteError && <p role="alert" className={s.error}>{deleteError}</p>}
          </div>
        </Modal.Body>
        <Modal.Footer>
          <div className="reminder-actions">
            <Button size="large" use="danger" loading={saving} onClick={deleteReminder}>Удалить</Button>
            <Button size="large" disabled={saving} onClick={back}>Отменить</Button>
          </div>
        </Modal.Footer>
      </Modal>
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
          <dt>Когда</dt><dd>{formatFull(reminder.date)}</dd>
          <dt>Повтор</dt><dd>{formatRepeat(reminder)}</dd>
          {Boolean(reminder.repeatEvery && reminder.repeatUnit) && (
            <>
              <dt>Следующая дата</dt>
              <dd>{reminder.nextDate ? formatFull(reminder.nextDate) : '—'}</dd>
            </>
          )}
          <dt>Чаты доставки</dt><dd>{loading ? 'Загрузка…' : error ?? (chats.map(chat => chat.title).join(', ') || 'Чаты не указаны')}</dd>
          {reminder.lastSentAt && (
            <>
              <dt>Последний раз</dt>
              <dd>{formatFull(reminder.lastSentAt)}</dd>
            </>
          )}
          <dt>Автор</dt><dd>{reminder.authorName ?? '—'}</dd>
        </dl>
      </Modal.Body>

      <Modal.Footer>
        <div className={canDelete ? 'reminder-actions' : undefined}>
          <Button size="medium" className="reminder-primary" use="accent" onClick={() => { onClose(); onEdit(reminder); }}>Редактировать</Button>
          {canDelete && <Button size="medium" onClick={() => setConfirmDelete(true)}>Удалить</Button>}
        </div>
      </Modal.Footer>
    </Modal>
  );
}
