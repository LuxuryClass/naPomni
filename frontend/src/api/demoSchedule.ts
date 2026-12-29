import { occurrenceKey, type Reminder, type ReminderOccurrence } from '../types/reminder';
import { dayKey } from '../utils/date';

function repeatDate(start: Date, unit: Reminder['repeatUnit'], offset: number) {
  const date = new Date(start);
  if (unit === 'Month' || unit === 'Year') {
    // Считаем от исходной даты, чтобы после 28 февраля снова получить 31 марта.
    date.setMonth(start.getMonth() + offset * (unit === 'Year' ? 12 : 1), 1);
    const last = new Date(date.getFullYear(), date.getMonth() + 1, 0);
    date.setDate(Math.min(start.getDate(), last.getDate()));
  } else {
    date.setDate(start.getDate() + offset * (unit === 'Week' ? 7 : 1));
  }
  return date;
}

// В деморежиме используем часовой пояс браузера. В API даты рассчитает сервер.
export function expandReminder(schedule: Reminder, previous: ReminderOccurrence[] = [], now = new Date()) {
  const { startLocal, repeatUnit, repeatEvery, reminderId } = schedule;
  const start = new Date(startLocal);
  const today = dayKey(now);
  const end = new Date(now.getFullYear(), now.getMonth() + 2, 1);
  const byDate = new Map(previous.map(item => [item.occurrenceDate, item]));
  const rows: ReminderOccurrence[] = [];

  // Для старых серий пропускаем даты до начала архивного периода.
  const archiveStart = new Date(now.getFullYear(), now.getMonth() - 1, 1);
  const months = (archiveStart.getFullYear() - start.getFullYear()) * 12 + archiveStart.getMonth() - start.getMonth();
  const days = Math.floor((archiveStart.getTime() - start.getTime()) / 86400000);
  const units = { Day: days, Week: days / 7, Month: months, Year: months / 12 };
  const interval = repeatUnit && repeatEvery && repeatEvery > 0 ? repeatEvery : 0;
  const first = repeatUnit && interval ? Math.max(0, Math.floor(units[repeatUnit] / interval)) : 0;

  // До конца следующего месяца, минимум три даты для редких повторений.
  for (let i = first; ; i++) {
    const date = repeatDate(start, repeatUnit, i * interval);
    if (!Number.isFinite(date.getTime()) || date.getFullYear() > 9999 || (rows.length >= 3 && date >= end)) break;
    if (interval && date < archiveStart) continue;
    const occurrenceDate = dayKey(date);
    const old = byDate.get(occurrenceDate);
    const completedAt = old?.completedAt ?? null;
    rows.push({
      ...schedule,
      id: occurrenceKey(reminderId, occurrenceDate),
      occurrenceDate,
      scheduledAt: date.toISOString(),
      status: completedAt ? 'Completed' : occurrenceDate < today ? 'Overdue' : 'Pending',
      completedAt,
      lastDelivery: old?.lastDelivery ?? null,
    });
    if (!interval) break;
  }
  if (!rows.length) throw new Error('Недопустимая дата напоминания.');
  const nextFireAt = rows.find(row => Date.parse(row.scheduledAt) > now.getTime())?.scheduledAt ?? null;
  return rows.map(row => ({ ...row, nextFireAt }));
}
