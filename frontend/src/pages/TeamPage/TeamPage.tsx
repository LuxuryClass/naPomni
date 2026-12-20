import { useAppLayout } from '../../components/layout/AppLayout';
import { InviteModal } from './Invite';
import { TelegramModal } from './TelegramModal';
import { useState } from 'react';
import { generatePath, Link, useNavigate } from 'react-router-dom';
import { Button, DropdownMenu, MenuItem, Modal } from '@skbkontur/react-ui';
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
  onAction: (action: TeamAction) => void;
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
  const channels = useChannels(team.id);
  const members = teamMembers(user, team);
  const admin = team.role === 'Admin';
  const lastAdmin = admin && members.filter(m => m.role === 'Admin').length === 1;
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

  function confirm() {
    if (!pending) return;
    try {
      onAction(pending);
      cancel();
      if (pending.type === 'delete' || pending.type === 'leave') navigate(ROUTES.main, { replace: true });
    } catch (e) {
      setError(e instanceof Error && !(e instanceof DOMException) ? e.message : 'Не удалось сохранить изменения.');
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
        {admin && <Button onClick={() => setEditing(true)}>Редактировать</Button>}
      </section>

      <section>
        <div className={s.actions}>
          <h2>Участники <span className={s.count}>{members.length}</span></h2>
          {admin && <Button onClick={() => setInviting(true)}>Пригласить</Button>}
        </div>
        <ul>
          {members.map(member => {
            const self = member.userId === user.id;
            const isAdmin = member.role === 'Admin';
            return (
              <li key={member.userId} className={s.member}>
                <span>{member.email}{self && <span className={s.count}>вы</span>}</span>
                <span className={s.role}>
                  {isAdmin && <IconJewelCrownRegular24 color="#DA9A00" align="none" />}
                  {isAdmin ? 'Администратор' : 'Сотрудник'}
                </span>
                {admin && !(self && lastAdmin) && (
                  <DropdownMenu caption={
                    <Button use="text" aria-label={`Действия с участником ${member.email}`}>
                      <IconUiMenuDots3HRegular20 align="none" />
                    </Button>
                  }>
                    <MenuItem onClick={() => setPending({ type: isAdmin ? 'demote' : 'promote', userId: member.userId })}>
                      {isAdmin ? labels.demote : labels.promote}
                    </MenuItem>
                    {!self && <MenuItem onClick={() => setPending({ type: 'exclude', userId: member.userId })}>
                      <span className={s.danger}>{labels.exclude}</span>
                    </MenuItem>}
                  </DropdownMenu>
                )}
              </li>
            );
          })}
        </ul>
        {lastAdmin && <p>Чтобы выйти или снять с себя права, назначьте другого администратора.</p>}
      </section>

      <section>
        <div className={s.actions}>
          <h2>Каналы доставки</h2>
          {admin && <Button onClick={() => setTelegram('connect')}>Подключить Telegram-чат</Button>}
        </div>
        <p>Деморежим. Чаты хранятся в браузере, сообщения в Telegram не отправляются.</p>
        {channels.loading ? <p>Загружаем чаты…</p> : channels.error ? (
          <p>{channels.error} <Button onClick={channels.reload}>Повторить</Button></p>
        ) : channels.items.length === 0 ? <p>Нет подключённых Telegram-чатов.</p> : (
          <ul>
            {channels.items.map(channel => (
              <li key={channel.channelTargetId} className={s.channel}>
                <span>{channel.title}</span>
                <span>{channel.type}</span>
                {admin && <Button use="text" onClick={() => setTelegram(channel)}>Отключить</Button>}
                {channel.errorMessage && <span className={s.danger}>{channel.errorMessage}</span>}
              </li>
            ))}
          </ul>
        )}
      </section>

      <footer className={s.actions}>
        <Button disabled={lastAdmin} onClick={() => setPending({ type: 'leave' })}>{labels.leave}</Button>
        {admin && <Button onClick={() => setPending({ type: 'delete' })}><span className={s.danger}>{labels.delete}</span></Button>}
      </footer>

      {admin && inviting && <InviteModal teamId={team.id} user={user} onClose={() => setInviting(false)} />}
      {admin && telegram && <TelegramModal user={user} teamId={team.id}
        chat={telegram === 'connect' ? undefined : telegram}
        onClose={() => setTelegram(undefined)}
        onSuccess={() => { setTelegram(undefined); channels.reload(); }} />}

      {admin && editing && <TeamFormModal team={team} onClose={() => setEditing(false)} onSave={draft => {
        onAction({ type: 'edit', draft });
        setEditing(false);
      }} />}

      {pending && (
        <Modal onClose={cancel} width="min(520px, 96vw)">
          <Modal.Header>{labels[pending.type]}?</Modal.Header>
          <Modal.Body>
            <div className={s.message}>
              {target && <p>Участник <b>{target.email}</b></p>}
              {pending.type === 'promote' && 'Участник сможет управлять составом и удалить команду.'}
              {pending.type === 'demote' && 'Участник потеряет доступ к управлению командой.'}
              {pending.type === 'exclude' && 'Участник потеряет доступ к напоминаниям команды.'}
              {pending.type === 'leave' && `Вы потеряете доступ к команде «${team.name}» и её напоминаниям.`}
              {pending.type === 'delete' && `Команда «${team.name}» исчезнет из вашего демоаккаунта. Отменить удаление нельзя.`}
              {error && <p role="alert" className={s.danger}>{error}</p>}
            </div>
          </Modal.Body>
          <Modal.Footer>
            <div className={s.actions}>
              <Button use={pending.type === 'promote' ? 'accent' : 'danger'} onClick={confirm}>{labels[pending.type]}</Button>
              <Button onClick={cancel}>Отменить</Button>
            </div>
          </Modal.Footer>
        </Modal>
      )}
    </div>
  );
}
