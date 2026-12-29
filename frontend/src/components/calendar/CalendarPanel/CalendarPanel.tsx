import { type KeyboardEvent, useEffect, useMemo, useRef, useState } from 'react';
import { Calendar, ThemeContext, ThemeFactory } from '@skbkontur/react-ui';
import type { ReminderOccurrence, Team } from '../../../types';
import { calendarTheme } from '../../../styles/calendarTheme';
import { dayKey, formatDayTitle, formatTime, parsePickerDate, toPickerValue } from '../../../utils/date';
import { getReminderStatus } from '../../../utils/reminderStatus';
import { ReminderStatus } from '../../reminders/ReminderStatus/ReminderStatus';
import { TeamLabel } from '../../teams/TeamLabel/TeamLabel';
import s from './CalendarPanel.module.css';

const cellSize = '48px';
const panelTheme = ThemeFactory.create({
  // 7 колонок по 60 px и два боковых отступа по 2,5 px.
  calendarCellWidth: '60px',
  calendarPaddingX: '2.5px',
  calendarCellHeight: cellSize,
  calendarCellLineHeight: cellSize,
  calendarGridRowSpacing: '0px',
  calendarCellFontSize: '24px',
  dateSelectFontSize: '24px',
  calendarWrapperHeight: '440px',
}, calendarTheme);

interface Props {
  onMonthChange: (date: Date, includeNext?: boolean) => void;
  reminders: ReminderOccurrence[];
  teams: Team[];
  onOpenReminder: (reminder: ReminderOccurrence) => void;
  onCompleteReminder: (id: string) => Promise<void>;
}

const DAY_HEADING = new Intl.DateTimeFormat('ru-RU', { day: 'numeric', month: 'long' });
const WEEKDAY = new Intl.DateTimeFormat('ru-RU', { weekday: 'short' });
const DAY_OFFSETS = new Map([
  ['ArrowLeft', -1], ['ArrowRight', 1], ['ArrowUp', -7], ['ArrowDown', 7],
]);

export function CalendarPanel({ reminders, teams, onOpenReminder, onCompleteReminder, onMonthChange }: Props) {
  const [selectedDate, setSelectedDate] = useState(() => new Date());
  const selectedButton = useRef<HTMLButtonElement>(null);
  const focusSelectedDay = useRef(false);
  const currentYear = new Date().getFullYear();
  const firstYear = currentYear - 5;
  const lastYear = currentYear + 5;
  const selectedKey = dayKey(selectedDate);

  useEffect(() => {
    if (focusSelectedDay.current) {
      selectedButton.current?.focus();
      focusSelectedDay.current = false;
    }
  }, [selectedDate]);

  const byDay = useMemo(() => {
    const days = new Map<string, ReminderOccurrence[]>();
    const sorted = [...reminders].sort((a, b) => Date.parse(a.scheduledAt) - Date.parse(b.scheduledAt));
    for (const reminder of sorted) {
      const key = reminder.occurrenceDate;
      const items = days.get(key);
      if (items) items.push(reminder);
      else days.set(key, [reminder]);
    }
    return days;
  }, [reminders]);

  const selectedItems = byDay.get(selectedKey) ?? [];
  const teamsById = new Map(teams.map(team => [team.id, team]));
  const handleDayKeyDown = (event: KeyboardEvent<HTMLButtonElement>) => {
    const offset = DAY_OFFSETS.get(event.key);
    if (offset === undefined) return;
    event.preventDefault();
    const next = new Date(selectedDate.getFullYear(), selectedDate.getMonth(), selectedDate.getDate() + offset);
    if (next.getFullYear() < firstYear || next.getFullYear() > lastYear) return;

    focusSelectedDay.current = true;
    onMonthChange(next);
    setSelectedDate(next);
  };

  return (
    <aside className={s.calendar} aria-label="Календарь напоминаний">
      <ThemeContext.Provider value={panelTheme}>
        <Calendar
          value={toPickerValue(selectedDate)}
          minDate={`01.01.${firstYear}`}
          maxDate={`31.12.${lastYear}`}
          onMonthChange={({ year, month }) => onMonthChange(new Date(year, month - 1, 1), true)}
          onValueChange={value => {
            const date = parsePickerDate(value);
            onMonthChange(date);
            setSelectedDate(date);
          }}
          renderDay={props => {
            const date = parsePickerDate(props.date);
            const items = byDay.get(dayKey(date)) ?? [];
            const overdue = items.some(item => getReminderStatus(item) === 'overdue');

            return (
              <Calendar.Day
                {...props}
                ref={props.isSelected ? selectedButton : undefined}
                className={s.day}
                style={{ width: cellSize, height: cellSize }}
                tabIndex={props.isSelected ? 0 : -1}
                aria-pressed={props.isSelected}
                aria-current={props.isToday ? 'date' : undefined}
                aria-label={items.length ? `${formatDayTitle(date)}. Напоминаний: ${items.length}` : formatDayTitle(date)}
                onKeyDown={handleDayKeyDown}
              >
                {date.getDate()}
                {items.length > 0 && <span className={s.dot} data-overdue={overdue} aria-hidden="true" />}
              </Calendar.Day>
            );
          }}
        />
      </ThemeContext.Provider>

      <section key={selectedKey} className={s.dayPanel}>
        <h2 className={s.dayTitle}>Задачи на {DAY_HEADING.format(selectedDate)}</h2>

        {selectedItems.length === 0 ? (
          <p className={s.empty}>В этот день напоминаний нет.</p>
        ) : (
          <div className={s.dayScroll}>
            <ul className={s.list}>
              {selectedItems.map(reminder => {
                const team = teamsById.get(reminder.teamId);
                return (
                  <li className={s.reminder} key={reminder.id} data-reminder-id={reminder.id} data-series-id={reminder.reminderId}>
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
                      <span>{WEEKDAY.format(new Date(reminder.scheduledAt))}, {formatTime(reminder.scheduledAt)}</span>
                    </span>
                    {reminder.description && <span className={s.description}>{reminder.description}</span>}
                  </li>
                );
              })}
            </ul>
          </div>
        )}
      </section>
    </aside>
  );
}
