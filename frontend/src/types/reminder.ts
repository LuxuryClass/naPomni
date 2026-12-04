import type { RepeatUnit } from './enums';

export interface Reminder {
  id: string;
  title: string;
  description: string;
  date: string;
  teamId: string;
  completed?: boolean;
  repeatEvery?: number | null;
  repeatUnit?: RepeatUnit | null;
}

export interface ReminderDraft {
  title: string;
  description: string;
  date: string;
  teamId: string;
  repeatEvery?: number | null;
  repeatUnit?: RepeatUnit | null;
}
