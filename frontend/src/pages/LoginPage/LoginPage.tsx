import { useState, type FormEvent } from 'react';
import { useRevalidator } from 'react-router-dom';
import { Button, Input } from '@skbkontur/react-ui';
import { authenticate, currentUser, useDemoAuth } from '../../api/auth';
import { DEMO_ADMIN } from '../../mocks';
import s from './LoginPage.module.css';

export function LoginPage() {
  const { revalidate } = useRevalidator();
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const register = mode === 'register';

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setBusy(true);
    setError('');
    try {
      await authenticate(mode, email, password);
      await revalidate();
      if (!currentUser()) {
        setError('Не удалось сохранить сессию. Проверьте, разрешены ли cookie для сайта.');
        setBusy(false);
      }
    } catch (reason) {
      setError(reason instanceof TypeError || reason instanceof DOMException ? 'Не удалось войти. Попробуйте ещё раз.' :
        reason instanceof Error ? reason.message : 'Не удалось войти.');
      setBusy(false);
    }
  }

  return (
    <main className={s.page}>
      <form className={s.form} onSubmit={submit}>
        <h1>{register ? 'Регистрация в НаПомни' : 'Вход в НаПомни'}</h1>
        {window.location.hash.startsWith('#invite=') && <p>Войдите или зарегистрируйтесь, чтобы принять приглашение в команду.</p>}
        {useDemoAuth ? <>
          <small>Деморежим. Аккаунт хранится в этом браузере. Используйте тестовый пароль.</small>
          <small>Чтобы посмотреть роль администратора команды, зарегистрируйтесь с почтой <b>{DEMO_ADMIN.email}</b>.
            Если аккаунт уже создан, войдите с его паролем. В демокомандах остальные пользователи — сотрудники. В своей команде создатель становится администратором.</small>
        </> : <small>Вход через сервер. Команды и напоминания пока демонстрационные.</small>}
        <div className={s.field}>
          <label htmlFor="login-email">Электронная почта</label>
          <Input size="large" id="login-email" type="email" autoComplete="username" required maxLength={254} width="100%" value={email} onValueChange={setEmail} />
        </div>
        <div className={s.field}>
          <label htmlFor="login-password">{register ? 'Пароль (от 8 символов)' : 'Пароль'}</label>
          <Input size="large" id="login-password" type="password" autoComplete={register ? 'new-password' : 'current-password'} required
            minLength={register ? 8 : undefined} maxLength={100} width="100%" value={password} onValueChange={setPassword} />
        </div>
        {error && <p role="alert">{error}</p>}
        <Button size="large" type="submit" use="primary" loading={busy}>{register ? 'Зарегистрироваться' : 'Войти'}</Button>
        <Button size="large" type="button" use="text" disabled={busy} onClick={() => {
          setMode(register ? 'login' : 'register');
          setPassword('');
          setError('');
        }}>{register ? 'Уже есть аккаунт? Войти' : 'Создать аккаунт'}</Button>
      </form>
    </main>
  );
}
