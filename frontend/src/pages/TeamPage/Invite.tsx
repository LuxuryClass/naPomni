import { useCallback, useState } from 'react';
import { Button, Input, Modal } from '@skbkontur/react-ui';
import { generatePath, Link, Navigate, useLocation, useNavigate, useOutletContext } from 'react-router-dom';
import { useDemoAuth } from '../../api/auth';
import { ApiError, errorMessage } from '../../api/client';
import * as api from '../../api/inviteRequests';
import * as demo from '../../api/teams';
import { ConfirmActions } from '../../components/ConfirmModal';
import { useAsync } from '../../hooks/useAsync';
import type { UserProfile } from '../../types';
import { ROUTES } from '../../routes';
import s from './TeamPage.module.css';

interface Props {
  user: UserProfile;
  teamId: string;
  onClose: () => void;
}

export function InviteModal({ user, teamId, onClose }: Props) {
  const load = useCallback(async (signal: AbortSignal) =>
    useDemoAuth ? null : api.fetchInvite(teamId, signal), [teamId]);
  const { state, updateData, reload } = useAsync(load);
  const [message, setMessage] = useState('');
  const [confirm, setConfirm] = useState<'renew' | 'revoke' | null>(null);
  const [busy, setBusy] = useState(false);
  const invite = !state.loading && state.ok ? state.data : null;
  const active = invite?.status === 'Active' ? invite : null;
  const link = active ? window.location.origin + '/#invite=' + encodeURIComponent(active.token) : '';
  const revoke = confirm === 'revoke';
  const canReplace = active || invite?.status === 'Unavailable';

  async function submit() {
    if (busy) return;
    setBusy(true);
    setMessage('');
    try {
      if (revoke) {
        await api.revokeInvite(teamId);
        updateData(() => null);
        setMessage('Ссылка отозвана.');
      } else {
        if (useDemoAuth) {
          const { token, expiresAt } = demo.getInvite(user, teamId, confirm === 'renew');
          updateData(() => ({ teamId, status: 'Active', token, expiresAt: new Date(expiresAt).toISOString() }));
        } else {
          const created = await api.createInvite(teamId);
          updateData(() => created);
        }
        if (confirm === 'renew') setMessage('Предыдущая ссылка больше не действует.');
      }
      setConfirm(null);
    } catch (reason) {
      setMessage(errorMessage(reason, 'Не удалось изменить приглашение. Попробуйте ещё раз.'));
    } finally {
      setBusy(false);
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
    <Modal onClose={onClose} disableClose={busy} width="min(540px, 96vw)">
      <Modal.Header>Пригласить участников</Modal.Header>
      <Modal.Body>
        <div className={s.dialog}>
          <p>Ссылка действует 7 дней. По ней могут вступить несколько сотрудников.</p>
          {useDemoAuth && <p className={s.note}>Деморежим. Откройте ссылку под другим аккаунтом в этом же профиле браузера.</p>}
          {state.loading ? <p>Проверяем приглашение…</p> : !state.ok && (
            <p role="alert">{errorMessage(state.error, 'Не удалось загрузить приглашение.')}</p>
          )}
          {invite?.status === 'Expired' && <p>Срок действия ссылки истёк.</p>}
          {invite?.status === 'Unavailable' && <p>Не удалось восстановить ссылку. Создайте новую или отзовите текущую.</p>}
          {active && <>
            <Input width="100%" aria-label="Ссылка на приглашение" readOnly value={link} />
            <p>Действует до {new Date(active.expiresAt).toLocaleString('ru-RU')}.</p>
          </>}
          {confirm && <p>{revoke ? 'Отозвать ссылку? Вступить по ней больше не получится.' : 'Заменить ссылку? Старая сразу перестанет действовать.'}</p>}
          {message && <span role="status">{message}</span>}
        </div>
      </Modal.Body>
      <Modal.Footer>
        <div className={s.actions}>
          {!state.loading && !state.ok && <Button onClick={reload}>Повторить</Button>}
          {confirm && (
            <ConfirmActions busy={busy} confirmText={revoke ? 'Отозвать ссылку' : 'Заменить ссылку'} cancelText="Отмена"
              onConfirm={submit} onCancel={() => { setMessage(''); setConfirm(null); }} />
          )}
          {!confirm && canReplace && <>
            {active && <Button use="accent" onClick={copy}>Скопировать ссылку</Button>}
            <Button onClick={() => { setMessage(''); setConfirm('renew'); }}>Создать новую</Button>
            {!useDemoAuth && <Button use="text" onClick={() => { setMessage(''); setConfirm('revoke'); }}>
              <span className={s.danger}>Отозвать</span>
            </Button>}
          </>}
          {!state.loading && state.ok && !canReplace && (
            <Button use="accent" loading={busy} onClick={submit}>Получить ссылку</Button>
          )}
        </div>
      </Modal.Footer>
    </Modal>
  );
}

export function InvitePage() {
  const { hash } = useLocation();
  const token = new URLSearchParams(hash.slice(1)).get('invite');
  return token ? <InvitePreview key={token} token={token} /> : <Navigate to={ROUTES.main} replace />;
}

function InvitePreview({ token }: { token: string }) {
  const user = useOutletContext<UserProfile>();
  const navigate = useNavigate();
  const [error, setError] = useState('');
  const [joining, setJoining] = useState(false);
  const load = useCallback(async (signal: AbortSignal) =>
    useDemoAuth ? demo.previewInvite(token) : api.previewInvite(token, signal), [token]);
  const { state, reload } = useAsync(load);
  const team = !state.loading && state.ok ? state.data : null;

  async function accept() {
    if (!team || joining) return;
    setJoining(true);
    setError('');
    try {
      const teamId = useDemoAuth ? demo.joinTeam(user, token) : await api.joinTeam(team.id, token);
      navigate(generatePath(ROUTES.teamEditor, { teamId }), { replace: true });
    } catch (reason) {
      if (reason instanceof ApiError && reason.status === 404) reload();
      else setError(errorMessage(reason, 'Не удалось вступить. Проверьте, действует ли приглашение.'));
      setJoining(false);
    }
  }

  return (
    <main className={s.invitePage}>
      <div className={s.dialog}>
        {state.loading ? <p>Проверяем приглашение…</p> : team ? <>
          <h1>Приглашение в команду</h1>
          <h2>{team.name}</h2>
          <p>Вы вошли как {user.email}. После вступления участники увидят вашу почту.</p>
          <Button size="medium" use="accent" loading={joining} onClick={accept}>Вступить в команду</Button>
        </> : <>
          <h1>Приглашение недоступно</h1>
          {state.ok ? <p>Ссылка устарела, заменена или создана в другом профиле браузера.</p> : <>
            <p role="alert">{errorMessage(state.error, 'Не удалось проверить приглашение.')}</p>
            <Button onClick={reload}>Повторить</Button>
          </>}
        </>}
        {error && <p role="alert" className={s.error}>{error}</p>}
        <Link to={ROUTES.main}>К напоминаниям</Link>
      </div>
    </main>
  );
}
