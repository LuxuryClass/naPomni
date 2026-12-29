import { useEffect } from 'react';
import { Outlet, useLoaderData, useRevalidator } from 'react-router-dom';
import { currentUser, useDemoAuth } from '../api/auth';
import { LoginPage } from '../pages/LoginPage/LoginPage';
import type { UserProfile } from '../types';

export function RequireAuth() {
  const user = useLoaderData<UserProfile | null>();
  const { revalidate } = useRevalidator();

  useEffect(() => {
    if (!useDemoAuth) {
      const refresh = () => { void revalidate(); };
      window.addEventListener('focus', refresh);
      return () => window.removeEventListener('focus', refresh);
    }
    if (!user) return;
    // Аккаунт может быть деактивирован в другой вкладке.
    function checkSession() {
      if (!currentUser()) void revalidate();
    }
    window.addEventListener('storage', checkSession);
    return () => window.removeEventListener('storage', checkSession);
  }, [user, revalidate]);

  return user ? <Outlet key={user.id} context={user} /> : <LoginPage />;
}
