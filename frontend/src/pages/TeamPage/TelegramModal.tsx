import { useEffect, useState } from 'react';
import { Button, Input, Modal } from '@skbkontur/react-ui';
import { connectDemoChat, disconnectChat, startBinding } from '../../api/channels';
import type { ChannelTarget, UserProfile } from '../../types';
import s from './TeamPage.module.css';

interface Props {
  user: UserProfile;
  teamId: string;
  chat?: ChannelTarget;
  onClose: () => void;
  onSuccess: () => void;
}

export function TelegramModal({ user, teamId, chat, onClose, onSuccess }: Props) {
  const [binding, setBinding] = useState<ReturnType<typeof startBinding>>();
  const [title, setTitle] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!busy || !binding) return;
    const timer = window.setTimeout(() => {
      try {
        connectDemoChat(user, binding, title);
        onSuccess();
      } catch (e) {
        setError(e instanceof Error ? e.message : 'Не удалось подключить группу.');
        setBusy(false);
      }
    }, 900);
    return () => window.clearTimeout(timer);
  }, [busy, binding, title, user, onSuccess]);

  function submit() {
    setError('');
    try {
      if (chat) {
        disconnectChat(user, teamId, chat.channelTargetId);
        onSuccess();
      } else if (!binding || Date.now() >= binding.expiresAt) {
        setBinding(startBinding(user, teamId));
      } else {
        setBusy(true);
      }
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Не удалось изменить список чатов.');
    }
  }

  return (
    <Modal onClose={onClose} width="min(520px, 96vw)">
      <Modal.Header>{chat ? 'Отключить Telegram-чат?' : 'Подключить Telegram-чат'}</Modal.Header>
      <Modal.Body>
        <div className={s.dialog}>
          {chat ? <p>«{chat.title}» исчезнет из списка чатов для новых напоминаний этой команды.</p> : <>
            <p className={s.note}>Деморежим. Подключение имитируется в браузере. Бот не отправляет сообщения.</p>
            {!binding ? <p>В рабочей версии вы перейдёте в Telegram по одноразовой ссылке, выберете группу и добавите в неё бота НаПомни.</p> : <>
              <p>Введите название группы, чтобы проверить подключение. Запрос действует до {new Date(binding.expiresAt).toLocaleTimeString('ru-RU')}.</p>
              <Input aria-label="Название группы" width="100%" placeholder="Например, Разработка" maxLength={100}
                value={title} disabled={busy} onValueChange={setTitle} />
              {busy && <span role="status">Ожидаем подтверждения от демобота…</span>}
            </>}
          </>}
          {error && <span role="alert" className={s.danger}>{error}</span>}
        </div>
      </Modal.Body>
      <Modal.Footer>
        <div className={s.actions}>
          <Button use={chat ? 'danger' : 'accent'} loading={busy} onClick={submit} disabled={!!binding && !title.trim()}>
            {chat ? 'Отключить' : binding ? 'Подключить группу' : 'Начать демонстрацию'}
          </Button>
          <Button onClick={onClose}>Отмена</Button>
        </div>
      </Modal.Footer>
    </Modal>
  );
}
