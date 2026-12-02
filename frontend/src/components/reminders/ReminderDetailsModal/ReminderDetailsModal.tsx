import { useId, useState } from 'react';
import { Button, Modal } from '@skbkontur/react-ui';
import type { Reminder, Team } from '../../../types';
import { formatFull, formatTime } from '../../../utils/date';
import { TeamLabel } from '../../teams/TeamLabel/TeamLabel';
import s from './ReminderDetailsModal.module.css';

const shortMonth = new Intl.DateTimeFormat('ru-RU', { month: 'short' });

interface Props {
  reminder: Reminder;
  team?: Team;
  onClose: () => void;
  onEdit: (reminder: Reminder) => void;
  onDelete: (id: string) => Promise<void>;
}

export function ReminderDetailsModal({ reminder, team, onClose, onEdit, onDelete }: Props) {
  const titleId = useId();
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const date = new Date(reminder.date);
  const elapsed = date.getTime() < Date.now();

  const deleteReminder = async () => {
    setDeleting(true);
    await onDelete(reminder.id);
    setDeleting(false);
  };

return (
  <Modal onClose={onClose} width={800} aria-labelledby={titleId}>
    <Modal.Header>
      <div className={s.header}>
        <time className={s.date} dateTime={reminder.date} title={formatFull(reminder.date)}>
          <b>{date.getDate()}</b>
          <span>{shortMonth.format(date).replace(/\.$/, '')}</span>
        </time>
        <div className={s.summary}>
          <h2 id={titleId}>{reminder.title}</h2>
          <span className={elapsed ? `${s.status} ${s.elapsed}` : s.status}>
            {elapsed ? 'Время прошло' : 'Ожидает'}
          </span>
          <div className={s.metadata}>
            {team && ( <TeamLabel name={team.name} color={team.color} /> )}
            <span>{formatTime(reminder.date)}</span>
          </div>
        </div>
      </div>
    </Modal.Header>

    <Modal.Body>
      {reminder.description && <p className={s.description}>{reminder.description}</p>}
    </Modal.Body>

    <Modal.Footer>
      <div className={s.actions}>
        {confirmDelete ? (
          <>
            <Button use="danger" loading={deleting} disabled={deleting} onClick={deleteReminder}>Точно удалить?</Button>
            <Button disabled={deleting} onClick={() => setConfirmDelete(false)}>Отмена</Button>
          </>
        ) : (
          <>
            <Button onClick={() => { onClose(); onEdit(reminder); } }>Редактировать</Button>
            <Button onClick={() => setConfirmDelete(true)}>Удалить</Button>
          </>
        )}
      </div>
    </Modal.Footer>
  </Modal>
  );
}
