import type { Reminder } from '../types';

export function getReminderStatus(reminder: Reminder, now = Date.now()) {
  if (reminder.completed) return 'completed';
  return Date.parse(reminder.date) < now ? 'overdue' : 'pending';
}
