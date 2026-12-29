import type { ReminderOccurrence } from '../types';

const statusClass = { Pending: 'pending', Completed: 'completed', Overdue: 'overdue' } as const;

export function getReminderStatus(reminder: ReminderOccurrence) {
  return statusClass[reminder.status];
}
