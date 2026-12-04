import { useId } from 'react';
import { Button } from '@skbkontur/react-ui';
import { useChannels } from '../../../hooks/useChannels';
import s from './ReminderDestinations.module.css';

export function ReminderDestinations({ teamId }: { teamId: string }) {
  const titleId = useId();
  const { items, loading, error, reload } = useChannels(teamId);

  return (
    <section className={s.root} aria-labelledby={titleId}>
      <h3 id={titleId} className={s.title}>Куда придёт</h3>
      <div aria-live="polite" aria-busy={loading}>
        {loading ? <p className={s.hint}>Загружаем чаты команды…</p>
          : error ? (
            <div className={s.error}>
              <p>{error}</p>
              <Button size="small" onClick={reload}>Повторить</Button>
            </div>
          ) : items.length === 0 ? (
            <p className={s.hint}>У команды пока нет подключённых Telegram-чатов</p>
          ) : (
            <>
              <p className={s.hint}>Напоминание будет отправлено во все Telegram-чаты команды:</p>
              <ul className={s.list}>
                {items.map(channel => (
                  <li key={channel.channelTargetId}>
                    {channel.title}
                    {channel.errorMessage && <p className={s.warning}>Проблема доставки: {channel.errorMessage}</p>}
                  </li>
                ))}
              </ul>
            </>
          )}
      </div>
    </section>
  );
}
