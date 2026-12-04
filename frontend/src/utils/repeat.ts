import type { Reminder, RepeatUnit } from '../types';

const UNITS: Record<RepeatUnit, [string, string, string]> = {
  Day: ['день', 'дня', 'дней'],
  Week: ['неделю', 'недели', 'недель'],
  Month: ['месяц', 'месяца', 'месяцев'],
  Year: ['год', 'года', 'лет'],
};

export function formatRepeat(reminder: Pick<Reminder, 'repeatEvery' | 'repeatUnit'>): string {
  const { repeatEvery: count, repeatUnit: unit } = reminder;
  if (!unit || !count) return 'Без повтора';
  const forms = UNITS[unit];
  if (count === 1) return `${unit === 'Week' ? 'Каждую' : 'Каждый'} ${forms[0]}`;
  const last = count % 10;
  const lastTwo = count % 100;
  const word = lastTwo >= 11 && lastTwo <= 14 ? forms[2]
    : last === 1 ? forms[0] : last >= 2 && last <= 4 ? forms[1] : forms[2];
  const prefix = last === 1 && lastTwo !== 11 ? (unit === 'Week' ? 'Каждую' : 'Каждый') : 'Каждые';
  return `${prefix} ${count} ${word}`;
}
