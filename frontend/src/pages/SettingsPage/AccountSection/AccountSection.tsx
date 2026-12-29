import { useState } from 'react';
import { generatePath, Link } from 'react-router-dom';
import { Button, Modal } from '@skbkontur/react-ui';
import { IconTrashCanRegular24 } from '@skbkontur/icons/IconTrashCanRegular24';
import { deactivateAccount, logout, useDemoAuth } from '../../../api/auth';
import { getDeactivationPlan, type DeactivationPlan } from '../../../api/teams';
import { ConfirmActions } from '../../../components/ConfirmModal';
import { useAppLayout } from '../../../components/layout/AppLayout';
import { ROUTES } from '../../../routes';
import shared from '../SettingsPage.module.css';
import s from './AccountSection.module.css';

interface Props {
  requestAction: (action: () => void) => void;
}

export function AccountSection({ requestAction }: Props) {
  const { user, show } = useAppLayout();
  const [plan, setPlan] = useState<DeactivationPlan | null>(null);
  const [error, setError] = useState('');
  const [leaving, setLeaving] = useState(false);

  function openDeactivation() {
    try {
      setError('');
      setPlan(getDeactivationPlan(user));
    } catch {
      show('Не удалось проверить состав команд. Попробуйте ещё раз.');
    }
  }

  function confirm() {
    if (!plan || plan.blocked.length) return;
    try {
      const updated = deactivateAccount(plan);
      if (updated) {
        setPlan(updated);
        setError('Состав команд изменился. Проверьте обновлённый список.');
        return;
      }
      window.location.replace(ROUTES.login);
    } catch {
      setError('Не удалось деактивировать аккаунт. Попробуйте ещё раз.');
    }
  }

  async function handleLogout() {
    if (leaving) return;
    setLeaving(true);
    try {
      await logout();
      window.location.replace(ROUTES.login);
    } catch {
      setLeaving(false);
      show('Не удалось выйти. Попробуйте ещё раз.');
    }
  }

  return (
    <section className={shared.section} data-modal-open={!!plan}>
      <h3>Управление аккаунтом</h3>
      <div className={shared.row}>
        <div>
          <strong>Выход из аккаунта</strong>
          <p>Завершить текущую сессию</p>
        </div>
        <Button size="large" use="danger" loading={leaving} className="kontur-danger" onClick={() => requestAction(handleLogout)}>Выйти</Button>
      </div>
      {useDemoAuth && <>
        <button type="button" className={s.deactivate} onClick={() => requestAction(openDeactivation)}>
          <IconTrashCanRegular24 align="none" /> Деактивировать аккаунт
        </button>
        <p className={shared.hint}>После деактивации вы не сможете войти в аккаунт</p>
      </>}
      {plan && (
        <Modal width="min(700px, 96vw)" onClose={() => setPlan(null)} alignTop>
          <Modal.Header>{plan.blocked.length ? 'Деактивация недоступна' : 'Деактивировать аккаунт?'}</Modal.Header>
          <Modal.Body>
            <div className={s.consequences}>
              {plan.blocked.length ? (
                <>
                  <p>Вы единственный участник этих команд. Пригласите коллегу или удалите команду.</p>
                  {plan.blocked.map(team => (
                    <p key={team.id}>{team.name} — <Link to={generatePath(ROUTES.teamEditor, { teamId: team.id })}>
                      Перейти к команде
                    </Link></p>
                  ))}
                </>
              ) : (
                <>
                  <p>Вы больше не сможете войти в аккаунт. Напоминания останутся у команд.</p>
                  {plan.transfers.map(({ teamId, name, successor }) => (
                    <p key={teamId}>Администратором команды «{name}» станет {successor.email}.</p>
                  ))}
                </>
              )}
              {error && <p role="alert" className={shared.error}>{error}</p>}
            </div>
          </Modal.Body>
          <Modal.Footer>
            {plan.blocked.length
              ? <Button size="large" onClick={() => setPlan(null)}>Закрыть</Button>
              : <div className="reminder-actions kontur-danger">
                  <ConfirmActions large confirmText="Деактивировать аккаунт" cancelText="Отмена"
                    onConfirm={confirm} onCancel={() => setPlan(null)} />
                </div>}
          </Modal.Footer>
        </Modal>
      )}
    </section>
  );
}
