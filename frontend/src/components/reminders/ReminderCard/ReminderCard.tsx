import type { ReminderOccurrence, Team } from '../../../types';
import { ReminderDate } from '../ReminderDate/ReminderDate';
import { ReminderStatus } from '../ReminderStatus/ReminderStatus';
import { formatTime } from '../../../utils/date';
import { TeamLabel } from '../../teams/TeamLabel/TeamLabel';
import s from './ReminderCard.module.css';

interface Props {
  reminder: ReminderOccurrence;
  team?: Team;
  index: number;
  onOpen: (reminder: ReminderOccurrence) => void;
  onComplete: (id: string) => Promise<void>;
}

export function ReminderCard({ reminder, team, index, onOpen, onComplete }: Props) {
  return (
    <article data-reminder-id={reminder.id} data-series-id={reminder.reminderId} className={s.card} style={{ animationDelay: `${Math.min(index, 8) * 40}ms` }}>
      <button type="button" className={s.main} aria-haspopup="dialog" onClick={() => onOpen(reminder)}>
        <ReminderDate reminder={reminder} size="small" />
        <span className={s.body}>
          <span className={s.title}>{reminder.title}</span>
          <span className={s.teamChip}>
            {team && (
              <>
                <TeamLabel name={team.name} color={team.color} />
                <span>•</span>
              </>
            )}
            <span>{formatTime(reminder.scheduledAt)}</span>
          </span>
        </span>
      </button>
      <div className={s.status}>
        <ReminderStatus reminder={reminder} onComplete={onComplete} />
      </div>
    </article>
  );
}
