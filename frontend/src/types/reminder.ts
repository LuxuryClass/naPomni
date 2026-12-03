export interface Reminder {
  id: string;
  title: string;
  description: string;
  date: string;
  teamId: string;
  completed?: boolean;
}

export interface ReminderDraft {
  title: string;
  description: string;
  date: string;
  teamId: string;
}
