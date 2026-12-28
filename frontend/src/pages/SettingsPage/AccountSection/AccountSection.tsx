import { Button } from '@skbkontur/react-ui';
import { logout } from '../../../api/auth';
import { useAppLayout } from '../../../components/layout/AppLayout';
import { ROUTES } from '../../../routes';
import shared from '../SettingsPage.module.css';
import s from './AccountSection.module.css';

interface Props {
  requestAction: (action: () => void) => void;
}

export function AccountSection({ requestAction }: Props) {
  const { show } = useAppLayout();

  function handleLogout() {
    try {
      logout();
      window.location.replace(ROUTES.login);
    } catch {
      show('Не удалось выйти. Попробуйте ещё раз.');
    }
  }

  return (
    <section className={shared.section}>
      <h3>Управление аккаунтом</h3>
      <div className={shared.row}>
        <div>
          <strong>Выход из аккаунта</strong>
          <p>Завершить текущую сессию</p>
        </div>
        <Button size="large" use="danger" className={s.danger} onClick={() => requestAction(handleLogout)}>Выйти</Button>
      </div>
    </section>
  );
}
