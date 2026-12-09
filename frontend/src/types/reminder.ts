import type { RepeatUnit } from './enums';

export interface Reminder {
  id: string;
  authorName?: string;
  nextDate?: string;
  lastSentAt?: string;
  title: string;
  description: string;
  date: string;
  teamId: string;
  channelTargetIds?: string[];
  completed?: boolean;
  repeatEvery?: number | null;
  repeatUnit?: RepeatUnit | null;
}

export interface ReminderDraft {
  title: string;
  description: string;
  date: string;
  teamId: string;
  channelTargetIds?: string[];
  repeatEvery?: number | null;
  repeatUnit?: RepeatUnit | null;
}
