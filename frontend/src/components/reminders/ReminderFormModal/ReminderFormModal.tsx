import { IconTimeClockRegular16 } from '@skbkontur/icons/IconTimeClockRegular16';
// src/components/reminders/ReminderFormModal.tsx
import { useEffect, useMemo, useState } from 'react';
import { useBlocker } from 'react-router-dom';
import { Button, Checkbox, DatePicker, Input, Modal, Select, Textarea, ThemeContext, Token, TokenInput, TokenInputType } from '@skbkontur/react-ui';
import { calendarTheme } from '../../../styles/calendarTheme';
import type { ChannelTarget, Reminder, ReminderDraft, RepeatUnit, Team } from '../../../types';
import { formatTime, fromPickerValue, toPickerValue } from '../../../utils/date';
import { useChannels } from '../../../hooks/useChannels';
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
  const [date, setDate] = useState(initial ? toPickerValue(initial.date) : '');
  const [time, setTime] = useState(initial ? formatTime(initial.date) : '10:00');
  const [timeTouched, setTimeTouched] = useState(false);
  const timePattern = /^([01]\d|2[0-3]):[0-5]\d$/;
  const validTime = timePattern.test(time);
  // Дополняем незаконченный ввод, чтобы проверить, может ли он стать корректным временем.
  const timeError = !validTime && (timeTouched || !timePattern.test(time + '00:00'.slice(time.length)));
  const [teamId, setTeamId] = useState(initial?.teamId ?? defaultTeamId ?? '');
  const [channelTargetIds, setChannelTargetIds] = useState<string[]>(initial?.channelTargetIds ?? []);
  const { items: channels, loading: channelsLoading, error: channelsError, reload: reloadChannels } = useChannels(teamId);
  const [description, setDescription] = useState(initial?.description ?? '');
  const [repeatMode, setRepeatMode] = useState<'none' | 'repeat'>(initial?.repeatUnit ? 'repeat' : 'none');
  const [repeatEvery, setRepeatEvery] = useState(String(initial?.repeatEvery ?? 1));
  const [repeatUnit, setRepeatUnit] = useState<RepeatUnit>(initial?.repeatUnit ?? 'Day');
  const [saving, setSaving] = useState(false);
  const [confirmExit, setConfirmExit] = useState(false);
  const snapshot = JSON.stringify([
    title, description, date, time, teamId, [...channelTargetIds].sort(), repeatMode,
    repeatMode === 'repeat' ? [repeatEvery, repeatUnit] : null,
  ]);
  const [original] = useState(snapshot);
  const dirty = snapshot !== original;
  const blocker = useBlocker(dirty);

  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = true;
    };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);

  const requestClose = () => {
    if (saving) return;
    if (dirty) setConfirmExit(true);
    else onClose();
  };
  const stay = () => {
    setConfirmExit(false);
    if (blocker.state === 'blocked') blocker.reset();
  };
  const leave = () => {
    if (blocker.state === 'blocked') blocker.proceed();
    onClose();
  };
  const [errors, setErrors] = useState<{
    title?: boolean;
    date?: boolean;
    dateText?: string;
    time?: boolean;
    repeat?: boolean;
    channels?: boolean;
    team?: boolean;
  }>({});

  const teamItems = useMemo<[string, string][]>(() => teams.map(t => [t.id, t.name]), [teams]);

  const submit = async () => {
    if (saving || (teamId && (channelsLoading || channelsError))) return;
    const selectedChannelIds = [...new Set(channelTargetIds)].filter(id => channels.some(channel => channel.channelTargetId === id));
    setTimeTouched(true);
    const [hour, minute] = time.split(':').map(Number);

    const iso = validTime
      ? fromPickerValue(date, hour, minute)
      : fromPickerValue(date);

    const next: typeof errors = {};
    if (!teams.some(team => team.id === teamId)) next.team = true;
    if (channels.length > 0 && selectedChannelIds.length === 0) next.channels = true;
    const interval = Number(repeatEvery);
    if (repeatMode === 'repeat' && (
      !/^\d+$/.test(repeatEvery) || !Number.isInteger(interval) || interval < 1 || interval > 2147483647
    )) next.repeat = true;
    if (!validTime) next.time = true;
    if (!title.trim()) next.title = true;
    if (!iso) {
      next.date = true;
      next.dateText = 'Введите дату в формате ДД.ММ.ГГГГ';
    } else if (!editing && new Date(iso).getTime() < Date.now()) {
      next.date = true;
      next.dateText = 'Дата уже прошла';
    }
    setErrors(next);
    if (next.title || next.date || next.time || next.repeat || next.channels || next.team || !iso) {
      stay();
      return;
    }

    setSaving(true);
    try {
      await onSubmit({
        title: title.trim(), description: description.trim(), date: iso, teamId,
        repeatEvery: repeatMode === 'repeat' ? interval : null,
        repeatUnit: repeatMode === 'repeat' ? repeatUnit : null,
        channelTargetIds: selectedChannelIds,
      });
      leave();
    } catch {
      stay();
      // ошибку покажет родитель через Toast
    } finally {
      setSaving(false);
    }
  };

  if (confirmExit || blocker.state === 'blocked') {
    return (
      <Modal alignTop noClose mobileAppearance="top" disableClose={saving} onClose={stay} width="min(700px, 96vw)">
        <Modal.Header>Закрыть редактор напоминания?</Modal.Header>
        <Modal.Body><p className={s.confirmMessage}>Вы не сохранили внесённые изменения. Уверены, что хотите закрыть редактор напоминания?</p></Modal.Body>
        <Modal.Footer>
          <div className="reminder-actions">
            <Button size="large" className="reminder-primary" use="accent" disabled={saving} onClick={leave}>Закрыть</Button>
            <Button size="large" disabled={saving} onClick={stay}>Отмена</Button>
          </div>
        </Modal.Footer>
      </Modal>
    );
  }

  return (
    <Modal onClose={requestClose} width="min(780px, 96vw)">
      <Modal.Header>{editing ? 'Редактирование напоминания' : 'Создать напоминание'}</Modal.Header>
      <Modal.Body>
        <div className={s.form}>
          <label className={s.field}>
            <span className={s.label}>Название напоминания *</span>
            <Input size="medium" value={title} onValueChange={setTitle} placeholder="Название напоминания" width="100%" maxLength={200} error={errors.title} />
          </label>
          <label className={s.field}>
            <span className={s.label}>Описание задачи</span>
            <Textarea size="medium" value={description} onValueChange={setDescription} rows={1} width="100%" placeholder="Укажите, кто отвечает за задачу и что нужно сделать" />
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
                setChannelTargetIds([]);
                setErrors(previous => ({ ...previous, team: false, channels: false }));
              }}
              width="min(220px, 100%)"
            />
            {errors.team && <span className={s.error}>Выберите команду</span>}
          </label>
          <div className={s.field}>
            <span className={s.label}>Куда придёт</span>
            <span className={s.hint}>Деморежим. Сообщения в Telegram не отправляются.</span>
            {!teamId ? <span className={s.hint}>Сначала выберите команду</span>
              : channelsLoading ? <span className={s.hint}>Загружаем чаты команды…</span>
              : channelsError ? (
                <>
                  <span className={s.error}>{channelsError}</span>
                  <Button size="small" onClick={reloadChannels}>Повторить</Button>
                </>
              ) : channels.length === 0 ? (
                <span className={s.hint}>У команды пока нет подключённых Telegram-чатов</span>
              ) : (
                <>
                  <TokenInput<ChannelTarget> size="medium"
                    key={teamId}
                    aria-label="Куда придёт"
                    type={TokenInputType.WithReference}
                    selectedItems={channels.filter(channel => channelTargetIds.includes(channel.channelTargetId))}
                    onValueChange={selected => {
                      setChannelTargetIds([...new Set(selected.map(channel => channel.channelTargetId))]);
                      setErrors(previous => ({ ...previous, channels: false }));
                    }}
                    getItems={async query => channels
                      .filter(channel => !channelTargetIds.includes(channel.channelTargetId)
                        && channel.title.toLowerCase().includes(query.trim().toLowerCase()))}
                    itemToId={channel => channel.channelTargetId}
                    valueToString={channel => channel.title}
                    renderItem={channel => channel.title}
                    renderToken={(channel, props) => (
                      <Token key={channel.channelTargetId} {...props}>{channel.title}</Token>
                    )}
                    renderNotFound={() => channels.every(channel => channelTargetIds.includes(channel.channelTargetId))
                      ? 'Все чаты выбраны' : 'Чаты не найдены'}
                    hideMenuIfEmptyInputValue={false}
                    placeholder="Выберите Telegram-чаты"
                    width="100%"
                    error={errors.channels}
                  />
                  {errors.channels && <span className={s.error}>Выберите хотя бы один чат</span>}
                </>
              )}
          </div>
        </div>
        <div className="reminder-actions">
          <Button size="medium" className="reminder-primary" use="accent" loading={saving} disabled={Boolean(teamId) && (channelsLoading || Boolean(channelsError))} onClick={submit}>Сохранить</Button>
          <Button size="medium" onClick={requestClose}>Отменить</Button>
        </div>
      </Modal.Body>
    </Modal>
  );
}
