// src/components/reminders/ReminderFormModal.tsx
import { useMemo, useState } from 'react';
import { Button, DatePicker, Gapped, Input, Modal, Select, Textarea, Token, TokenInput, TokenInputType } from '@skbkontur/react-ui';
import type { ChannelTarget, Reminder, ReminderDraft, RepeatUnit, Team } from '../../../types';
import { formatTime, fromPickerValue, toPickerValue } from '../../../utils/date';
import { useChannels } from '../../../hooks/useChannels';
import s from './ReminderFormModal.module.css';

interface DestinationFields {
  channelTargetIds?: string[];
}

interface Props {
  teams: Team[];
  initial: (Reminder & DestinationFields) | null;
  defaultTeamId?: string;
  onClose: () => void;
  onSubmit: (draft: ReminderDraft & DestinationFields) => Promise<void>;
}

export function ReminderFormModal({ teams, initial, defaultTeamId, onClose, onSubmit }: Props) {
  const [title, setTitle] = useState(initial?.title ?? '');
  const [date, setDate] = useState(initial ? toPickerValue(initial.date) : '');
  const [time, setTime] = useState(initial ? formatTime(initial.date) : '10:00');
  const [teamId, setTeamId] = useState(initial?.teamId ?? defaultTeamId ?? '');
  const [channelTargetIds, setChannelTargetIds] = useState<string[]>(initial?.channelTargetIds ?? []);
  const { items: channels, loading: channelsLoading, error: channelsError, reload: reloadChannels } = useChannels(teamId);
  const [description, setDescription] = useState(initial?.description ?? '');
  const [repeatMode, setRepeatMode] = useState<'none' | 'repeat'>(initial?.repeatUnit ? 'repeat' : 'none');
  const [repeatEvery, setRepeatEvery] = useState(String(initial?.repeatEvery ?? 1));
  const [repeatUnit, setRepeatUnit] = useState<RepeatUnit>(initial?.repeatUnit ?? 'Day');
  const [saving, setSaving] = useState(false);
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
    const validTime = /^([01]\d|2[0-3]):[0-5]\d$/.test(time);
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
    } else if (!initial && new Date(iso).getTime() < Date.now()) {
      next.date = true;
      next.dateText = 'Дата уже прошла';
    }
    setErrors(next);
    if (next.title || next.date || next.time || next.repeat || next.channels || next.team || !iso) return;

    setSaving(true);
    try {
      await onSubmit({
        title: title.trim(), description: description.trim(), date: iso, teamId,
        repeatEvery: repeatMode === 'repeat' ? interval : null,
        repeatUnit: repeatMode === 'repeat' ? repeatUnit : null,
        channelTargetIds: selectedChannelIds,
      });
      onClose();
    } catch {
      // ошибку покажет родитель через Toast
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal onClose={onClose} width={520}>
      <Modal.Header>{initial ? 'Редактировать напоминание' : 'Новое напоминание'}</Modal.Header>
      <Modal.Body>
        <div className={s.form}>
          <label className={s.field}>
            <span className={s.label}>Название *</span>
            <Input value={title} onValueChange={setTitle} placeholder="Например, продлить лицензии" width="100%" maxLength={200} error={errors.title} />
          </label>
          <label className={s.field}>
            <span className={s.label}>Дата *</span>
            <DatePicker value={date} onValueChange={setDate} width="100%" error={errors.date} />
            {errors.dateText && (
              <span className={s.error}>{errors.dateText}</span>
            )}
          </label>
          <label className={s.field}>
            <span className={s.label}>Время *</span>
            <Input
              value={time}
              onValueChange={setTime}
              placeholder="ЧЧ:ММ"
              maxLength={5}
              width="100%"
              error={errors.time}
            />
            {errors.time
              ? <span className={s.error}>Введите время от 00:00 до 23:59</span>
              : <span className={s.hint}>По местному времени</span>}
          </label>
          <label className={s.field}>
            <span className={s.label}>Повтор</span>
            <Select<'none' | 'repeat'>
              items={[[ 'none', 'Без повтора' ], [ 'repeat', 'Повторять' ]]}
              value={repeatMode}
              onValueChange={setRepeatMode}
              width="100%"
            />
          </label>
          {repeatMode === 'repeat' && (
            <div className={s.field}>
              <div className={s.repeatRow}>
                <label className={s.field}>
                  <span className={s.label}>Интервал *</span>
                  <Input value={repeatEvery} onValueChange={setRepeatEvery} error={errors.repeat} width="100%" />
                </label>
                <label className={s.field}>
                  <span className={s.label}>Единица периода</span>
                  <Select<RepeatUnit>
                    items={[[ 'Day', 'Дни' ], [ 'Week', 'Недели' ], [ 'Month', 'Месяцы' ], [ 'Year', 'Годы' ]]}
                    value={repeatUnit}
                    onValueChange={setRepeatUnit}
                    width="100%"
                  />
                </label>
              </div>
              {errors.repeat && <span className={s.error}>Введите целое число от 1 до 2147483647</span>}
            </div>
          )}
          <label className={s.field}>
            <span className={s.label}>Команда *</span>
            <Select<string>
              items={teamItems}
              value={teamId || undefined}
              placeholder="Выберите команду"
              error={errors.team}
              onValueChange={id => {
                setTeamId(id);
                setChannelTargetIds([]);
                setErrors(previous => ({ ...previous, team: false, channels: false }));
              }}
              width="100%"
            />
            {errors.team && <span className={s.error}>Выберите команду</span>}
          </label>
          <div className={s.field}>
            <span className={s.label}>Куда придёт</span>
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
                  <TokenInput<ChannelTarget>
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
          <label className={s.field}>
            <span className={s.label}>Описание</span>
            <Textarea value={description} onValueChange={setDescription} rows={3} width="100%" placeholder="Подробности — их увидит только команда" />
          </label>
        </div>
      </Modal.Body>
      <Modal.Footer panel>
        <Gapped gap={8}>
          <Button use="primary" loading={saving} disabled={Boolean(teamId) && (channelsLoading || Boolean(channelsError))} onClick={submit}>Сохранить</Button>
          <Button onClick={onClose}>Отмена</Button>
        </Gapped>
      </Modal.Footer>
    </Modal>
  );
}
