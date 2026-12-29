import { Button } from '@skbkontur/react-ui';
import { useChannels } from '../../../hooks/useChannels';
import s from './ReminderDestinations.module.css';

export function ReminderDestinations({ teamId }: { teamId: string }) {
  const { chat, loading, error, reload } = useChannels(teamId);

  return (
    <div className={s.root} aria-live="polite" aria-busy={loading}>
      {loading ? 'Загружаем чат…' : error ? (
        <>
          <span className={s.warning}>{error}</span>
          <Button size="small" onClick={reload}>Повторить</Button>
        </>
      ) : chat ? (
        <>
          {chat.title}
          {chat.errorMessage && <span className={s.warning}>{chat.errorMessage}</span>}
        </>
      ) : 'Telegram-чат не подключён'}
    </div>
  );
}
