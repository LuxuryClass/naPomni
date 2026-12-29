import type { DeliveryStatus, RepeatUnit } from './enums';

export interface ReminderDraft {
  title: string;
  description: string;
  teamId: string;
  startLocal: string;
  timeZoneId: string;
  repeatEvery: number | null;
  repeatUnit: RepeatUnit | null;
}

export interface Reminder extends ReminderDraft {
  reminderId: string;
  version: number;
  authorName?: string;
  nextFireAt: string | null;
}

export interface LastDelivery {
  deliveryId: string;
  channelTargetId: string;
  status: DeliveryStatus;
  scheduledAt: string;
  deliveredAt: string | null;
  lastError: string | null;
}

export interface ReminderOccurrence extends Reminder {
  // Ключ карточки в интерфейсе. На сервер уходят reminderId и occurrenceDate отдельно.
  id: string;
  occurrenceDate: string;
  scheduledAt: string;
  status: 'Pending' | 'Completed' | 'Overdue';
  completedAt: string | null;
  lastDelivery: LastDelivery | null;
}

export function occurrenceKey(reminderId: string, occurrenceDate: string) {
  return `${reminderId}:${occurrenceDate}`;
}
