import { Button } from '@skbkontur/react-ui';
import { useDemoAuth } from '../../../api/auth';
import { useChannels } from '../../../hooks/useChannels';
import { useDelivery } from '../../../hooks/useDelivery';
import type { LastDelivery, ReminderOccurrence } from '../../../types';
import { formatFull } from '../../../utils/date';
import { ChannelInfo } from '../../channels/ReminderDestinations/ReminderDestinations';
import s from './ReminderDelivery.module.css';

type Props = { reminder: ReminderOccurrence };

export function ReminderDelivery({ reminder }: Props) {
  const channel = useChannels(reminder.teamId);
  return (
    <>
      <dt>Telegram-чат</dt>
      <dd><ChannelInfo {...channel} /></dd>
      {!useDemoAuth && (
        <>
          <dt>Доставка</dt>
          <dd><DeliveryStatus reminder={reminder} channel={channel} /></dd>
        </>
      )}
    </>
  );
}

function deliveryText(delivery: LastDelivery | null, reminder: ReminderOccurrence, connected: boolean) {
  if (!delivery) {
    if (reminder.status === 'Completed') return 'Напоминание выполнено. Отправки нет.';
    if (!connected) return 'Нет данных об отправке';
    return Date.parse(reminder.scheduledAt) > Date.now() ? 'Запланирована' : 'Нет данных об отправке';
  }
  switch (delivery.status) {
    case 'Pending': return 'В очереди';
    case 'Sending': return 'Отправляется';
    case 'Delivered': return delivery.deliveredAt ? 'Доставлено ' + formatFull(delivery.deliveredAt) : 'Доставлено';
    case 'Failed': return 'Не удалось отправить';
  }
}

function DeliveryStatus({ reminder, channel }: Props & { channel: ReturnType<typeof useChannels> }) {
  const { delivery, error, checking, retrying, retry, refresh } = useDelivery(reminder);
  const failed = delivery?.status === 'Failed';
  const detached = delivery && !channel.loading && !channel.error &&
    channel.chat?.channelTargetId !== delivery.channelTargetId;

  return (
    <div className={s.status} aria-live="polite">
      {error ? <span className={s.error}>{error}</span> : <>
        <span className={failed ? s.error : undefined}>
          {checking && !delivery ? 'Проверяем доставку…' : deliveryText(delivery, reminder, !!channel.chat)}
        </span>
        {failed && delivery.lastError && delivery.lastError !== channel.chat?.errorMessage && (
          <span className={s.note}>{delivery.lastError}</span>
        )}
        {detached && <span className={s.note}>Чат этой отправки больше не подключён к команде.</span>}
      </>}
      {failed && !error && !detached && channel.chat && (
        <Button size="small" loading={retrying} disabled={checking} onClick={retry}>Повторить отправку</Button>
      )}
      {(error || (!checking && !retrying && !failed && delivery?.status !== 'Delivered')) && (
        <Button size="small" use="link" onClick={() => { refresh(); channel.reload(); }}>Обновить статус</Button>
      )}
    </div>
  );
}
