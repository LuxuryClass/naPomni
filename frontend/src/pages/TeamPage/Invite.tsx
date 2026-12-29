import { useDemoAuth } from '../../api/auth';
import { ConfirmActions } from '../../components/ConfirmModal';
import { useState } from 'react';
import { Button, Input, Modal } from '@skbkontur/react-ui';
import { generatePath, Link, Navigate, useNavigate, useOutletContext } from 'react-router-dom';
import { getInvite, joinTeam, previewInvite, type Invite } from '../../api/teams';
import type { UserProfile } from '../../types';
import { ROUTES } from '../../routes';
import s from './TeamPage.module.css';

interface Props {
  user: UserProfile;
  teamId: string;
  onClose: () => void;
}

export function InviteModal({ user, teamId, onClose }: Props) {
  const [invite, setInvite] = useState<Invite>();
  const [message, setMessage] = useState('');
  const [renew, setRenew] = useState(false);
  const link = invite ? window.location.origin + '/#invite=' + invite.token : '';

  function generate() {
    try {
      setInvite(getInvite(user, teamId, renew));
      setMessage(renew ? 'Предыдущая ссылка больше не действует.' : '');
      setRenew(false);
    } catch {
      setMessage('Не удалось создать приглашение. Проверьте права и доступ к хранилищу браузера.');
    }
  }

  async function copy() {
    try {
      await navigator.clipboard.writeText(link);
      setMessage('Ссылка скопирована.');
    } catch {
      setMessage('Скопируйте ссылку вручную из поля выше.');
    }
  }

  return (
    <Modal onClose={onClose} width="min(540px, 96vw)">
      <Modal.Header>Пригласить участников</Modal.Header>
      <Modal.Body>
        <div className={s.dialog}>
          <p>Ссылка действует 7 дней. По ней могут вступить несколько сотрудников.</p>
          <p className={s.note}>Деморежим. Откройте ссылку под другим аккаунтом в этом же профиле браузера.</p>
          {invite && <>
            <Input width="100%" aria-label="Ссылка на приглашение" readOnly value={link} />
            <p>Действует до {new Date(invite.expiresAt).toLocaleString('ru-RU')}.</p>
            {renew && <p>Заменить ссылку? Старая сразу перестанет действовать.</p>}
          </>}
          <span role="status">{message}</span>
        </div>
      </Modal.Body>
      <Modal.Footer>
        <div className={s.actions}>
          {!invite ? <Button use="accent" onClick={generate}>Получить ссылку</Button> : renew ? (
            <ConfirmActions confirmText="Заменить ссылку" cancelText="Отмена"
              onConfirm={generate} onCancel={() => setRenew(false)} />
          ) : <>
            <Button use="accent" onClick={copy}>Скопировать ссылку</Button>
            <Button onClick={() => { setMessage(''); setRenew(true); }}>Создать новую</Button>
          </>}
        </div>
      </Modal.Footer>
    </Modal>
  );
}

export function InvitePage() {
  const user = useOutletContext<UserProfile>();
  const navigate = useNavigate();
  const [error, setError] = useState('');
  const token = new URLSearchParams(window.location.hash.slice(1)).get('invite');
  if (!token) return <Navigate to={ROUTES.main} replace />;
  const team = useDemoAuth ? previewInvite(token) : null;

  function accept() {
    try {
      const teamId = joinTeam(user, token!);
      navigate(generatePath(ROUTES.teamEditor, { teamId }), { replace: true });
    } catch {
      setError('Не удалось вступить. Проверьте, действует ли приглашение.');
    }
  }

  return (
    <main className={s.invitePage}>
      <div className={s.dialog}>
        <h1>{team ? 'Приглашение в команду' : 'Приглашение недоступно'}</h1>
        {team ? <>
          <h2>{team.name}</h2>
          <p>Вы вошли как {user.email}. После вступления участники увидят вашу почту.</p>
          <Button size="medium" use="accent" onClick={accept}>Вступить в команду</Button>
        </> : <p>Ссылка устарела, заменена или создана в другом профиле браузера.</p>}
        {error && <p role="alert">{error}</p>}
        <Link to={ROUTES.main}>К напоминаниям</Link>
      </div>
    </main>
  );
}
