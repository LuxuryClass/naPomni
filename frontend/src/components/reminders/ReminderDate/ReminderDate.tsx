import type { ReminderOccurrence } from '../../../types';
import { getReminderStatus } from '../../../utils/reminderStatus';
import { formatFull } from '../../../utils/date';
import s from './ReminderDate.module.css';

export function ReminderDate({ reminder, size }: { reminder: ReminderOccurrence, size?: 'small' | 'large' }) {
  const { scheduledAt: date } = reminder;
  const parsedDate = new Date(date)
  const shortMonth = new Intl.DateTimeFormat('ru-RU', { month: 'short' });

  return (
    <time
      className={s.date + ' ' + (size === 'large' ? s.large : s.small)}
      data-status={getReminderStatus(reminder)}
      dateTime={date}
      title={formatFull(date)}
    >
      <b>{parsedDate.getDate()}</b>
      <span>{shortMonth.format(parsedDate).replace(/\.$/, '')}</span>
    </time>
  )
}
