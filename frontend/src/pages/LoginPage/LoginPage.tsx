import { Button, Input } from '@skbkontur/react-ui';
import { useNavigate } from 'react-router-dom';
import { ROUTES } from '../../routes';
import s from './LoginPage.module.css';

export function LoginPage() {
  const navigate = useNavigate();

  return (
    <main className={s.page}>
      <form className={s.form} noValidate onSubmit={event => {
        event.preventDefault();
        navigate(ROUTES.main);
      }}>
        <h1>Вход в НаПомни</h1>
        <div className={s.field}>
          <label htmlFor="login-email">Электронная почта</label>
          <Input size="large" id="login-email" type="email" width="100%" />
        </div>
        <div className={s.field}>
          <label htmlFor="login-password">Пароль</label>
          <Input size="large" id="login-password" type="password" width="100%" />
        </div>
        <Button size="large" type="submit" use="primary">Войти</Button>
      </form>
    </main>
  );
}
