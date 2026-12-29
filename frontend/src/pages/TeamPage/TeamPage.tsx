import { isAdmin, teamActionGuard, teamPermissions } from '../../utils/teamPermissions';
import { ConfirmModal } from '../../components/ConfirmModal';
import { useAppLayout } from '../../components/layout/AppLayout';
import { InviteModal } from './Invite';
import { TelegramModal } from './TelegramModal';
import { useCallback, useState } from 'react';
import { useDemoAuth } from '../../api/auth';
import { fetchMembers } from '../../api/teamRequests';
import { useAsync } from '../../hooks/useAsync';
import { ApiError, errorMessage } from '../../api/client';
import { generatePath, Link, useNavigate } from 'react-router-dom';
import { Button, DropdownMenu, MenuItem } from '@skbkontur/react-ui';
import { IconArrowCLeftRegular20 } from '@skbkontur/icons/IconArrowCLeftRegular20';
import { IconJewelCrownRegular24 } from '@skbkontur/icons/IconJewelCrownRegular24';
import { IconUiMenuDots3HRegular20 } from '@skbkontur/icons/IconUiMenuDots3HRegular20';
import { teamMembers } from '../../api/teams';
import { TeamFormModal } from '../../components/teams/TeamFormModal';
import { TeamIcon } from '../../components/teams/TeamIcon';
import { useChannels } from '../../hooks/useChannels';
import { ROUTES } from '../../routes';
import type { ChannelTarget, Team, TeamAction, UserProfile } from '../../types';
import s from './TeamPage.module.css';

interface Props {
  team: Team;
  user: UserProfile;
  onAction: (action: TeamAction) => Promise<void>;
}

const labels = {
  promote: 'Назначить администратором',
  demote: 'Снять права администратора',
  exclude: 'Исключить из команды',
  leave: 'Покинуть команду',
  delete: 'Удалить команду',
};

type Confirmation = Exclude<TeamAction, { type: 'edit' }>;

export function TeamPage() {
  const { activeTeam, user, updateTeam } = useAppLayout();
  if (!activeTeam) return null;

  return <TeamDetails key={activeTeam.id} team={activeTeam} user={user}
    onAction={action => updateTeam(activeTeam.id, action)} />;
}

function TeamDetails({ team, user, onAction }: Props) {
  const navigate = useNavigate();
  const { show, reloadTeams } = useAppLayout();
  const { chat, loading, error: chatError, reload } = useChannels(team.id);
  const loadMembers = useCallback(async (signal: AbortSignal) =>
    useDemoAuth ? teamMembers(user, team) : fetchMembers(team.id, signal), [user, team]);
  const { state, reload: reloadMembers } = useAsync(loadMembers);
  const members = !state.loading && state.ok ? state.data : [];
  const [busy, setBusy] = useState(false);
  const rights = teamPermissions(team);
  const checkAction = teamActionGuard(team, members, user.id);
  const can = (action: TeamAction) => !checkAction(action);
  const canLeave = !state.loading && state.ok && can({ type: 'leave' });
  const [inviting, setInviting] = useState(false);
  const [telegram, setTelegram] = useState<'connect' | ChannelTarget>();
  const [editing, setEditing] = useState(false);
  const [pending, setPending] = useState<Confirmation | null>(null);
  const [error, setError] = useState('');
  const target = pending && 'userId' in pending ? members.find(m => m.userId === pending.userId) : null;

  function cancel() {
    setPending(null);
    setError('');
  }

  async function confirm() {
    if (!pending || busy || !can(pending)) return;
    setBusy(true);
    try {
      await onAction(pending);
      cancel();
      if ('userId' in pending && !useDemoAuth && pending.userId !== user.id) reloadMembers();
      if (pending.type === 'delete' || pending.type === 'leave') navigate(ROUTES.main, { replace: true });
    } catch (e) {
      if (e instanceof ApiError && [403, 404, 409].includes(e.status)) {
        cancel();
        show(e.message);
        reloadTeams();
        return;
      }
      setError(errorMessage(e, 'Не удалось сохранить изменения.'));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className={s.page}>
      <header className={s.header}>
        <Link to={generatePath(ROUTES.teamReminders, { teamId: team.id })} aria-label="К напоминаниям команды">
          <IconArrowCLeftRegular20 align="none" />
        </Link>
        <h1>Информация о команде</h1>
      </header>

      <section className={s.summary}>
        <span className={s.badge} style={{ background: team.color }}>
          <TeamIcon icon={team.icon} short={team.short} />
        </span>
        <h2>{team.name}</h2>
        {rights.edit && <Button onClick={() => setEditing(true)}>Редактировать</Button>}
      </section>

      <section>
        <div className={s.actions}>
          <h2>Участники {!state.loading && state.ok && <span className={s.count}>{members.length}</span>}</h2>
          {rights.invite && <Button onClick={() => setInviting(true)}>Пригласить</Button>}
        </div>
        {state.loading ? <p>Загружаем участников…</p> : !state.ok && (
          <p role="alert">{errorMessage(state.error, 'Не удалось загрузить участников.')} <Button onClick={reloadMembers}>Повторить</Button></p>
        )}
        <ul>
          {members.map(member => {
            const self = member.userId === user.id;
            const memberAdmin = isAdmin(member.role);
            const changeRole: TeamAction = { type: memberAdmin ? 'demote' : 'promote', userId: member.userId };
            const exclude: TeamAction = { type: 'exclude', userId: member.userId };
            return (
              <li key={member.userId} className={s.member}>
                <span>{member.email}{self && <span className={s.count}>вы</span>}</span>
                <span className={s.role}>
                  {memberAdmin && <IconJewelCrownRegular24 color="#DA9A00" align="none" />}
                  {memberAdmin ? 'Администратор' : 'Сотрудник'}
                </span>
                {can(changeRole) && (
                  <DropdownMenu aria-label={`Действия с участником ${member.email}`} caption={
                    <Button use="text">
                      <IconUiMenuDots3HRegular20 align="none" />
                    </Button>
                  }>
                    <MenuItem onClick={() => setPending(changeRole)}>
                      {memberAdmin ? labels.demote : labels.promote}
                    </MenuItem>
                    {can(exclude) && <MenuItem onClick={() => setPending(exclude)}>
                      <span className={s.danger}>{labels.exclude}</span>
                    </MenuItem>}
                  </DropdownMenu>
                )}
              </li>
            );
          })}
        </ul>
        {!state.loading && state.ok && !canLeave && <p>Чтобы выйти или снять с себя права, назначьте другого администратора.</p>}
      </section>

      <section>
        <div className={s.actions}>
          <h2>Канал доставки</h2>
          {!useDemoAuth && rights.manageChannels && !loading && !chatError && !chat && (
            <Button onClick={() => setTelegram('connect')}>Подключить Telegram-чат</Button>
          )}
        </div>
        {useDemoAuth && <p>Деморежим. Сообщения в Telegram не отправляются.</p>}
        {loading ? <p>Загружаем чат…</p> : chatError ? (
          <p>{chatError} <Button onClick={reload}>Повторить</Button></p>
        ) : !chat ? <p>Telegram-чат не подключён.</p> : (
          <div className={s.channel}>
            <span>{chat.title}</span>
            <span>{chat.type}</span>
            {!useDemoAuth && rights.manageChannels && <Button use="text" onClick={() => setTelegram(chat)}>Отключить</Button>}
            {chat.errorMessage && <span className={s.danger}>{chat.errorMessage}</span>}
          </div>
        )}
      </section>

      <footer className={s.actions}>
        <Button disabled={!canLeave} onClick={() => setPending({ type: 'leave' })}>{labels.leave}</Button>
        {rights.delete && <Button onClick={() => setPending({ type: 'delete' })}><span className={s.danger}>{labels.delete}</span></Button>}
      </footer>

      {rights.invite && inviting && <InviteModal teamId={team.id} user={user} onClose={() => {
        setInviting(false);
        if (!useDemoAuth) reloadMembers();
      }} />}
      {!useDemoAuth && rights.manageChannels && telegram && <TelegramModal teamId={team.id}
        chat={telegram === 'connect' ? undefined : telegram}
        onClose={() => setTelegram(undefined)}
        onSuccess={() => { setTelegram(undefined); reload(); }} />}

      {rights.edit && editing && <TeamFormModal team={team} onClose={() => setEditing(false)} onSave={async draft => {
        await onAction({ type: 'edit', draft });
        setEditing(false);
      }} />}

      {pending && can(pending) && (
        <ConfirmModal busy={busy} title={labels[pending.type] + '?'} actionsClassName={s.actions}
          tone={pending.type === 'promote' ? 'accent' : 'danger'}
          confirmText={labels[pending.type]} onConfirm={confirm} onCancel={cancel}>
          <div className={s.message}>
            {target && <p>Участник <b>{target.email}</b></p>}
            {pending.type === 'promote' && 'Участник сможет управлять составом и удалить команду.'}
            {pending.type === 'demote' && 'Участник потеряет доступ к управлению командой.'}
            {pending.type === 'exclude' && 'Участник потеряет доступ к напоминаниям команды.'}
            {pending.type === 'leave' && `Вы потеряете доступ к команде «${team.name}» и её напоминаниям.`}
            {pending.type === 'delete' && `Команда «${team.name}» будет удалена для всех участников. Отменить удаление нельзя.`}
            {error && <p role="alert" className={s.danger}>{error}</p>}
          </div>
        </ConfirmModal>
      )}
    </div>
  );
}
