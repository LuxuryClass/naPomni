import { Outlet, useLoaderData } from 'react-router-dom';
import { LoginPage } from '../pages/LoginPage/LoginPage';
import type { UserProfile } from '../types';

export function RequireAuth() {
  const user = useLoaderData<UserProfile | null>();
  return user ? <Outlet context={user} /> : <LoginPage />;
}
