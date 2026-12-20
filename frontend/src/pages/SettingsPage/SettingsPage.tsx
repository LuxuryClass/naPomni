import { Button } from '@skbkontur/react-ui';
import { logout } from '../../api/auth';
import { useAppLayout } from '../../components/layout/AppLayout';
import { ROUTES } from '../../routes';
import s from './SettingsPage.module.css';

export function SettingsPage() {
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
    <header className={s.header}>
      <h1>Настройки</h1>
      <Button size="large" onClick={handleLogout}>Выйти из аккаунта</Button>
    </header>
  );
}
