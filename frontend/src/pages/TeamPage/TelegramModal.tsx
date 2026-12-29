import { ConfirmModal } from '../../components/ConfirmModal';
import { useEffect, useEffectEvent, useRef, useState } from 'react';
import { Button, Modal } from '@skbkontur/react-ui';
import { cancelBinding, disconnectChat, fetchBindingStatus, startBinding } from '../../api/channelRequests';
import { ApiError, errorMessage } from '../../api/client';
import type { ChannelBindingDto } from '../../api/dto';
import type { ChannelTarget } from '../../types';
import s from './TeamPage.module.css';

const STATUS_POLL_INTERVAL_MS = 3_000;
const bindingStatusMessages = {
  Cancelled: 'Попытка подключения отменена. Получите новую ссылку.',
  Expired: 'Срок действия ссылки истёк. Получите новую ссылку.',
  Failed: 'Не удалось подключить Telegram-чат. Получите новую ссылку.',
};

type PollState =
  | { kind: 'waiting' }
  | { kind: 'requestError' | 'finished'; message: string };

interface Props {
  teamId: string;
  chat?: ChannelTarget;
  onClose: () => void;
  onSuccess: () => void;
}

export function TelegramModal({ teamId, chat, onClose, onSuccess }: Props) {
  const [binding, setBinding] = useState<ChannelBindingDto>();
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [cancelling, setCancelling] = useState(false);
  const [poll, setPoll] = useState<PollState>({ kind: 'waiting' });
  const pollController = useRef<AbortController | null>(null);
  const bindingId = binding?.bindingId;
  const locked = busy || cancelling;
  const onBindingCompleted = useEffectEvent(onSuccess);

  useEffect(() => {
    if (!bindingId || chat || locked || poll.kind !== 'waiting') return;

    const controller = new AbortController();
    pollController.current = controller;
    const { signal } = controller;
    let timer: number | undefined;

    async function checkStatus(id: string) {
      if (signal.aborted) return;
      try {
        const result = await fetchBindingStatus(teamId, id, signal);
        if (signal.aborted) return;

        if (result.status === 'Pending') {
          // Следующий опрос начинается после ответа на предыдущий.
          timer = window.setTimeout(() => { void checkStatus(id); }, STATUS_POLL_INTERVAL_MS);
        } else if (result.status === 'Completed') {
          onBindingCompleted();
        } else {
          setPoll({ kind: 'finished', message: result.errorMessage || bindingStatusMessages[result.status] });
        }
      } catch (reason) {
        if (signal.aborted) return;
        setPoll({ kind: 'requestError', message: errorMessage(reason, 'Не удалось проверить статус подключения.') });
      }
    }

    void checkStatus(bindingId);
    return () => {
      pollController.current = null;
      controller.abort();
      window.clearTimeout(timer);
    };
  }, [bindingId, chat, locked, poll.kind, teamId]);

  async function requestBinding() {
    if (locked) return;
    pollController.current?.abort();
    setBusy(true);
    setError('');
    try {
      setBinding(await startBinding(teamId));
      setPoll({ kind: 'waiting' });
    } catch (reason) {
      setError(errorMessage(reason, 'Не удалось получить ссылку подключения.'));
    } finally {
      setBusy(false);
    }
  }

  async function closeBinding() {
    if (locked) return;
    if (!bindingId || poll.kind === 'finished') {
      onClose();
      return;
    }

    pollController.current?.abort();
    setCancelling(true);
    setError('');
    try {
      const status = await cancelBinding(teamId, bindingId).catch(async (reason: unknown) => {
        if (!(reason instanceof ApiError) || reason.status !== 409) throw reason;

        // Worker мог завершить привязку, пока пользователь закрывал окно.
        const result = await fetchBindingStatus(teamId, bindingId);
        if (result.status === 'Pending') throw reason;
        return result.status;
      });

      if (status === 'Completed') onSuccess();
      else onClose();
    } catch (reason) {
      setError(errorMessage(reason, 'Не удалось отменить подключение.'));
    } finally {
      setCancelling(false);
    }
  }

  if (chat) {
    const targetId = chat.channelTargetId;

    async function disconnect() {
      if (locked) return;
      setBusy(true);
      setError('');
      try {
        await disconnectChat(teamId, targetId);
        onSuccess();
      } catch (reason) {
        setError(errorMessage(reason, 'Не удалось отключить Telegram-чат.'));
      } finally {
        setBusy(false);
      }
    }

    return (
      <ConfirmModal title="Отключить Telegram-чат?" actionsClassName={s.actions}
        confirmText="Отключить" cancelText="Отмена" busy={busy} onConfirm={disconnect} onCancel={onClose}>
        <div className={s.dialog}>
          <p>Напоминания команды больше не будут приходить в чат «{chat.title}».</p>
          {error && <span role="alert" className={s.danger}>{error}</span>}
        </div>
      </ConfirmModal>
    );
  }

  return (
    <Modal onClose={closeBinding} disableClose={locked} width="min(520px, 96vw)">
      <Modal.Header>Подключить Telegram-чат</Modal.Header>
      <Modal.Body>
        <div className={s.dialog}>
          <p>Откройте ссылку в Telegram, выберите группу и добавьте в неё бота НаПомни.</p>
          {binding && !locked && poll.kind !== 'finished' && <>
            <a href={binding.link} target="_blank" rel="noopener noreferrer">Открыть Telegram</a>
            <p>Ссылка действует до {new Date(binding.expiresAt).toLocaleString('ru-RU')}.</p>
          </>}
          {binding && !locked && (poll.kind === 'waiting' ? (
            <p role="status">Ожидаем подключения чата…</p>
          ) : <p role="alert" className={s.danger}>{poll.message}</p>)}
          {error && <span role="alert" className={s.danger}>{error}</span>}
        </div>
      </Modal.Body>
      <Modal.Footer>
        <div className={s.actions}>
          <Button use="accent" loading={busy} disabled={cancelling} onClick={requestBinding}>
            {binding ? 'Получить новую ссылку' : 'Получить ссылку'}
          </Button>
          {poll.kind === 'requestError' && !locked && (
            <Button onClick={() => setPoll({ kind: 'waiting' })}>Проверить статус ещё раз</Button>
          )}
          <Button onClick={closeBinding} disabled={locked}>Закрыть</Button>
        </div>
      </Modal.Footer>
    </Modal>
  );
}
