import { type KeyboardEvent, useEffect, useMemo, useRef, useState } from 'react';
import { ScrollContainer, Select } from '@skbkontur/react-ui';
import type { Reminder, Team } from '../../../types';
import { dayKey, formatDayTitle, formatTime } from '../../../utils/date';
import { getReminderStatus } from '../../../utils/reminderStatus';
import { ReminderStatus } from '../../reminders/ReminderStatus/ReminderStatus';
import { TeamLabel } from '../../teams/TeamLabel/TeamLabel';
import s from './CalendarPanel.module.css';

interface Props {
  reminders: Reminder[];
  teams: Team[];
  onOpenReminder: (reminder: Reminder) => void;
  onCompleteReminder: (id: string) => Promise<void>;
}

const MONTHS: [number, string][] = [
  [0, 'Январь'], [1, 'Февраль'], [2, 'Март'], [3, 'Апрель'],
  [4, 'Май'], [5, 'Июнь'], [6, 'Июль'], [7, 'Август'],
  [8, 'Сентябрь'], [9, 'Октябрь'], [10, 'Ноябрь'], [11, 'Декабрь'],
];

const DAY_HEADING = new Intl.DateTimeFormat('ru-RU', { day: 'numeric', month: 'long' });
const WEEKDAY = new Intl.DateTimeFormat('ru-RU', { weekday: 'short' });
const DAY_OFFSETS = new Map([
  ['ArrowLeft', -1], ['ArrowRight', 1], ['ArrowUp', -7], ['ArrowDown', 7],
]);

export function CalendarPanel({ reminders, teams, onOpenReminder, onCompleteReminder }: Props) {
  const [selectedDate, setSelectedDate] = useState(() => new Date());
  const selectedButton = useRef<HTMLButtonElement>(null);
  const focusSelectedDay = useRef(false);
  const now = new Date();
  const currentYear = now.getFullYear();
  const firstYear = currentYear - 5;
  const lastYear = currentYear + 5;
  const year = selectedDate.getFullYear();
  const month = selectedDate.getMonth();
  const selectedKey = dayKey(selectedDate);
  const todayKey = dayKey(now);

  useEffect(() => {
    if (focusSelectedDay.current) {
      selectedButton.current?.focus();
      focusSelectedDay.current = false;
    }
  }, [selectedDate]);

  const byDay = useMemo(() => {
    const days = new Map<string, Reminder[]>();
    const sorted = [...reminders].sort((a, b) => Date.parse(a.date) - Date.parse(b.date));
    for (const reminder of sorted) {
      const key = dayKey(new Date(reminder.date));
      const items = days.get(key);
      if (items) items.push(reminder);
      else days.set(key, [reminder]);
    }
    return days;
  }, [reminders]);

  const selectedItems = byDay.get(selectedKey) ?? [];
  const teamsById = new Map(teams.map(team => [team.id, team]));
  const yearItems = Array.from({ length: lastYear - firstYear + 1 }, (_, index) => firstYear + index);
  const firstWeekday = (new Date(year, month, 1).getDay() + 6) % 7;
  const daysInMonth = new Date(year, month + 1, 0).getDate();

  const changeMonth = (nextYear: number, nextMonth: number) => {
    const lastDay = new Date(nextYear, nextMonth + 1, 0).getDate();
    setSelectedDate(new Date(nextYear, nextMonth, Math.min(selectedDate.getDate(), lastDay)));
  };

  const handleDayKeyDown = (event: KeyboardEvent<HTMLButtonElement>) => {
    const offset = DAY_OFFSETS.get(event.key);
    if (offset === undefined) return;
    event.preventDefault();
    const next = new Date(year, month, selectedDate.getDate() + offset);
    if (next.getFullYear() < firstYear || next.getFullYear() > lastYear) return;

    focusSelectedDay.current = true;
    setSelectedDate(next);
  };

  return (
    <aside className={s.calendar} aria-label="Календарь напоминаний">
      <div className={s.header}>
        <Select<number>
          aria-label="Месяц"
          use="text"
          items={MONTHS}
          value={month}
          renderValue={value => <span className={s.periodLabel}>{MONTHS[value][1]}</span>}
          onValueChange={value => changeMonth(year, value)}
        />
        <Select<number>
          aria-label="Год"
          use="text"
          items={yearItems}
          value={year}
          renderValue={value => <span className={s.periodLabel}>{value}</span>}
          onValueChange={value => changeMonth(value, month)}
        />
      </div>

      <div className={s.days} role="group" aria-label="Дни текущего месяца">
        {Array.from({ length: daysInMonth }, (_, index) => {
          const day = index + 1;
          const date = new Date(year, month, day);
          const key = dayKey(date);
          const items = byDay.get(key) ?? [];
          const selected = key === selectedKey;
          const overdue = items.some(reminder => getReminderStatus(reminder, now.getTime()) === 'overdue');

          return (
            <button
              key={key}
              ref={selected ? selectedButton : undefined}
              type="button"
              className={s.day}
              style={day === 1 ? { gridColumnStart: firstWeekday + 1 } : undefined}
              data-weekend={date.getDay() === 0 || date.getDay() === 6}
              aria-pressed={selected}
              aria-current={key === todayKey ? 'date' : undefined}
              aria-label={items.length ? `${formatDayTitle(date)}. Напоминаний: ${items.length}` : formatDayTitle(date)}
              tabIndex={selected ? 0 : -1}
              onClick={() => setSelectedDate(date)}
              onKeyDown={handleDayKeyDown}
            >
              {day}
              {items.length > 0 && <span className={s.dot} data-overdue={overdue} aria-hidden="true" />}
            </button>
          );
        })}
      </div>

      <section className={s.dayPanel}>
        <h2 className={s.dayTitle}>Задачи на {DAY_HEADING.format(selectedDate)}</h2>

        {selectedItems.length === 0 ? (
          <p className={s.empty}>В этот день напоминаний нет.</p>
        ) : (
          <div className={s.dayScroll}>
            <ScrollContainer key={selectedKey} showScrollBar="never">
              <ul className={s.list}>
                {selectedItems.map(reminder => {
                  const team = teamsById.get(reminder.teamId);
                  return (
                    <li className={s.reminder} key={reminder.id}>
                      <button
                        type="button"
                        className={s.reminderTitle}
                        aria-haspopup="dialog"
                        onClick={() => onOpenReminder(reminder)}
                      >
                        {reminder.title}
                      </button>
                      <div className={s.reminderStatus}>
                        <ReminderStatus reminder={reminder} onComplete={onCompleteReminder} />
                      </div>
                      <span className={s.reminderMeta}>
                        {team && (
                          <>
                            <TeamLabel name={team.name} color={team.color} />
                            <span aria-hidden="true">•</span>
                          </>
                        )}
                        <span>{WEEKDAY.format(new Date(reminder.date))}, {formatTime(reminder.date)}</span>
                      </span>
                      {reminder.description && <span className={s.description}>{reminder.description}</span>}
                    </li>
                  );
                })}
              </ul>
            </ScrollContainer>
          </div>
        )}
      </section>
    </aside>
  );
}
