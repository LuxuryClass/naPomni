import { IconTimeClockRegular16 } from '@skbkontur/icons/IconTimeClockRegular16';
import { useDemoAuth } from '../../../api/auth';
import { useMemo, useState } from 'react';
import { useUnsavedChanges } from '../../../hooks/useUnsavedChanges';
import { ConfirmModal } from '../../ConfirmModal';
import { Button, Checkbox, DatePicker, Input, Modal, Select, Textarea, ThemeContext } from '@skbkontur/react-ui';
import { calendarTheme } from '../../../styles/calendarTheme';
import type { Reminder, ReminderDraft, RepeatUnit, Team } from '../../../types';
import { formatTime, fromPickerValue, toPickerValue } from '../../../utils/date';
import { ReminderDestinations } from '../../channels/ReminderDestinations/ReminderDestinations';
import s from './ReminderFormModal.module.css';

interface Props {
  teams: Team[];
  initial: Reminder | null;
  defaultTeamId?: string;
  onClose: () => void;
  onSubmit: (draft: ReminderDraft) => Promise<void>;
}

export function ReminderFormModal({ teams, initial, defaultTeamId, onClose, onSubmit }: Props) {
  const editing = initial !== null;
  const [title, setTitle] = useState(initial?.title ?? '');
  const [date, setDate] = useState(initial ? toPickerValue(initial.startLocal) : '');
  const [time, setTime] = useState(initial ? formatTime(initial.startLocal) : '10:00');
  const [timeTouched, setTimeTouched] = useState(false);
  const timePattern = /^([01]\d|2[0-3]):[0-5]\d$/;
  const validTime = timePattern.test(time);
  // Дополняем незаконченный ввод, чтобы проверить, может ли он стать корректным временем.
  const timeError = !validTime && (timeTouched || !timePattern.test(time + '00:00'.slice(time.length)));
  const [teamId, setTeamId] = useState(initial?.teamId ?? defaultTeamId ?? '');
  const [description, setDescription] = useState(initial?.description ?? '');
  const [repeatMode, setRepeatMode] = useState<'none' | 'repeat'>(initial?.repeatUnit ? 'repeat' : 'none');
  const [repeatEvery, setRepeatEvery] = useState(String(initial?.repeatEvery ?? 1));
  const [repeatUnit, setRepeatUnit] = useState<RepeatUnit>(initial?.repeatUnit ?? 'Day');
  const [saving, setSaving] = useState(false);
  const snapshot = JSON.stringify([
    title, description, date, time, teamId, repeatMode,
    repeatMode === 'repeat' ? [repeatEvery, repeatUnit] : null,
  ]);
  const [original] = useState(snapshot);
  const dirty = snapshot !== original;
  const { confirmExit, requestClose, stay, leave } = useUnsavedChanges(dirty, onClose, saving);
  const [errors, setErrors] = useState<{
    title?: string;
    description?: string;
    date?: boolean;
    dateText?: string;
    time?: boolean;
    repeat?: boolean;
    team?: boolean;
  }>({});

  const teamItems = useMemo<[string, string][]>(() => teams.map(t => [t.id, t.name]), [teams]);

  const submit = async () => {
    if (saving) return;
    setTimeTouched(true);
    const [hour, minute] = time.split(':').map(Number);

    const startLocal = validTime
      ? fromPickerValue(date, hour, minute)
      : fromPickerValue(date);

    const next: typeof errors = {};
    if (!teams.some(team => team.id === teamId)) next.team = true;
    const interval = Number(repeatEvery);
    if (repeatMode === 'repeat' && (
      !/^\d+$/.test(repeatEvery) || !Number.isInteger(interval) || interval < 1 || interval > 2147483647
    )) next.repeat = true;
    if (!validTime) next.time = true;
    if (!title.trim()) next.title = 'Введите название напоминания';
    else if (/[\p{Cc}\u2028\u2029]/u.test(title)) next.title = 'Укажите название в одну строку без управляющих символов';
    if (description.includes('\0')) next.description = 'Удалите нулевой символ из описания';
    if (!startLocal) {
      next.date = true;
      next.dateText = 'Введите дату в формате ДД.ММ.ГГГГ';
    } else if (!editing && new Date(startLocal).getTime() < Date.now()) {
      next.date = true;
      next.dateText = 'Дата уже прошла';
    }
    setErrors(next);
    if (Object.keys(next).length || !startLocal) {
      stay();
      return;
    }

    setSaving(true);
    try {
      await onSubmit({
        title: title.trim(), description: description.trim(), startLocal, teamId,
        timeZoneId: initial?.timeZoneId ?? Intl.DateTimeFormat().resolvedOptions().timeZone,
        repeatEvery: repeatMode === 'repeat' ? interval : null,
        repeatUnit: repeatMode === 'repeat' ? repeatUnit : null,
      });
      onClose();
    } catch {
      stay();
      // ошибку покажет родитель через Toast
    } finally {
      setSaving(false);
    }
  };

  if (confirmExit) {
    return (
      <ConfirmModal title="Закрыть редактор напоминания?" large width={700} busy={saving}
        tone="primary" confirmText="Закрыть" cancelText="Отмена" onConfirm={leave} onCancel={stay}>
        <p className={s.confirmMessage}>Вы не сохранили внесённые изменения. Уверены, что хотите закрыть редактор напоминания?</p>
      </ConfirmModal>
    );
  }

  return (
    <Modal onClose={requestClose} width="min(780px, 96vw)">
      <Modal.Header>{editing ? 'Редактирование напоминания' : 'Создать напоминание'}</Modal.Header>
      <Modal.Body>
        <div className={s.form}>
          {initial?.repeatUnit && <span>Указана дата начала серии. Изменения применятся ко всем повторениям.</span>}
          <label className={s.field}>
            <span className={s.label}>Название напоминания *</span>
            <Input size="medium" value={title} onValueChange={setTitle} placeholder="Название напоминания" width="100%" maxLength={200} error={!!errors.title} />
            {errors.title && <span className={s.error}>{errors.title}</span>}
          </label>
          <label className={s.field}>
            <span className={s.label}>Описание задачи</span>
            <Textarea size="medium" value={description} onValueChange={setDescription} rows={1} maxLength={2000} error={!!errors.description} width="100%" placeholder="Укажите, кто отвечает за задачу и что нужно сделать" />
            {errors.description && <span className={s.error}>{errors.description}</span>}
          </label>
          <fieldset className={s.group}>
            <legend>Когда</legend>
            <div className={s.schedule}>
            <div className={s.field}>
              <Input size="medium"
                aria-label="Время"
                rightIcon={<IconTimeClockRegular16 />}
                value={time}
                onValueChange={setTime}
                onFocus={() => setTimeTouched(false)}
                onBlur={() => setTimeTouched(true)}
                placeholder="ЧЧ:ММ"
                maxLength={5}
                width="100%"
                error={timeError}
              />
              {timeError && <span className={s.error}>Введите время от 00:00 до 23:59</span>}
            </div>
            <div className={s.field}>
              <ThemeContext.Provider value={calendarTheme}>
                <DatePicker aria-label="Дата" size="medium" value={date} onValueChange={setDate} width="100%" error={errors.date} />
              </ThemeContext.Provider>
              {errors.dateText && (
                <span className={s.error}>{errors.dateText}</span>
              )}
            </div>
            </div>
          </fieldset>
          <fieldset className={s.group}>
            <legend>Повтор</legend>
            <div className={s.repeatRow}>
              <label className={s.field}>
                <span className={s.label}>Интервал *</span>
                <Input size="medium" disabled={repeatMode === 'none'} value={repeatEvery} onValueChange={setRepeatEvery} error={repeatMode === 'repeat' && errors.repeat} width="100%" />
              </label>
              <label className={s.field}>
                <span className={s.label}>Единица периода</span>
                <Select<RepeatUnit> size="medium" disabled={repeatMode === 'none'}
                  items={[[ 'Day', 'Дни' ], [ 'Week', 'Недели' ], [ 'Month', 'Месяцы' ], [ 'Year', 'Годы' ]]}
                  value={repeatUnit}
                  onValueChange={setRepeatUnit}
                  width="100%"
                />
              </label>
            </div>
            {repeatMode === 'repeat' && errors.repeat && <span className={s.error}>Введите целое число от 1 до 2147483647</span>}
            <Checkbox checked={repeatMode === 'none'} onValueChange={checked => setRepeatMode(checked ? 'none' : 'repeat')}>
              Не повторять
            </Checkbox>
          </fieldset>
          <label className={s.field}>
            <span className={s.label}>Команда *</span>
            <Select<string> size="medium"
              items={teamItems}
              disabled={editing}
              value={teamId || undefined}
              placeholder="Выберите команду"
              error={errors.team}
              onValueChange={id => {
                setTeamId(id);
                setErrors(previous => ({ ...previous, team: false }));
              }}
              width="min(220px, 100%)"
            />
            {errors.team && <span className={s.error}>Выберите команду</span>}
          </label>
          <div className={s.field}>
            <span className={s.label}>Куда придёт</span>
            {useDemoAuth && <span className={s.hint}>Деморежим. Сообщения в Telegram не отправляются.</span>}
            {teamId ? <ReminderDestinations teamId={teamId} /> : <span className={s.hint}>Сначала выберите команду</span>}
          </div>
        </div>
        <div className="reminder-actions">
          <Button size="medium" className="reminder-primary" use="accent" loading={saving} onClick={submit}>Сохранить</Button>
          <Button size="medium" onClick={requestClose}>Отменить</Button>
        </div>
      </Modal.Body>
    </Modal>
  );
}
