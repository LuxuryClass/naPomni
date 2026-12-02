import { formatFull } from '../../../utils/date';
import s from './ReminderDate.module.css';

export function ReminderDate({ date, size }: { date: string, size?: 'small' | 'large' }) {
  const parsedDate = new Date(date)
  const shortMonth = new Intl.DateTimeFormat('ru-RU', { month: 'short' });

  return (
    <time className={s.date + ' ' + (size == 'large' ? s.large : s.small)} dateTime={date} title={formatFull(date)}>
      <b>{parsedDate.getDate()}</b>
      <span>{shortMonth.format(parsedDate).replace(/\.$/, '')}</span>
    </time>
  )
}