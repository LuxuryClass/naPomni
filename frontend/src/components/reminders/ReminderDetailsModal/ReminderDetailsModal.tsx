import { useId, useState } from 'react';
import { Button, Modal } from '@skbkontur/react-ui';
import type { Reminder, Team } from '../../../types';
import { ReminderDate } from '../ReminderDate/ReminderDate';
import { ReminderStatus } from '../ReminderStatus/ReminderStatus';
import { TeamLabel } from '../../teams/TeamLabel/TeamLabel';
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
  const titleId = useId();
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [deleting, setDeleting] = useState(false);

  const deleteReminder = async () => {
    setDeleting(true);
    await onDelete(reminder.id);
    setDeleting(false);
  };

return (
  <Modal onClose={onClose} width={800} aria-labelledby={titleId}>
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
