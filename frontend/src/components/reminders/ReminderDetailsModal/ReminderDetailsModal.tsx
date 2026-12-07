import { useId } from 'react';
import { Button, Modal } from '@skbkontur/react-ui';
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
  onDuplicate: (reminder: Reminder) => void;
}

export function ReminderDetailsModal({ reminder, team, onClose, onEdit, onComplete, onDuplicate }: Props) {
  const titleId = useId();
  const { items, loading, error } = useChannels(reminder.teamId);
  const chats = items.filter(chat => reminder.channelTargetIds?.includes(chat.channelTargetId));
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
          <dt>Куда придёт</dt><dd>{loading ? 'Загрузка…' : error ?? (chats.map(chat => chat.title).join(', ') || 'Чаты не указаны')}</dd>
          <dt>Последний раз</dt><dd>Нет данных</dd>
          <dt>Команда</dt><dd>{team?.name ?? 'Не указана'}</dd>
        </dl>
      </Modal.Body>

      <Modal.Footer>
        <div className="reminder-actions">
          <Button size="medium" onClick={() => { onClose(); onEdit(reminder); }}>Редактировать</Button>
          <Button size="medium" className="reminder-primary" use="accent" onClick={() => { onClose(); onDuplicate(reminder); }}>Дублировать</Button>
        </div>
      </Modal.Footer>
    </Modal>
  );
}
