import type { DeactivationPlan, UserProfile } from '../types';
import * as server from './authRequests';
import { DEMO_ADMIN } from '../mocks';
import { getDeactivationPlan, leaveSharedTeams } from './teams';

const sessionKey = 'napomni.demo.session';
const accountKey = (email: string) => 'napomni.demo.account.' + email;
export const useDemoAuth = import.meta.env.VITE_USE_MOCKS !== 'false';

// Пока команды и напоминания работают локально, им нужен синхронный доступ к профилю.
let serverUser: UserProfile | null = null;

export async function loadSession(signal: AbortSignal) {
  if (useDemoAuth) return currentUser();
  const user = await server.fetchSession(signal);
  signal.throwIfAborted();
  serverUser = user;
  return user;
}

interface DemoAccount {
  id: string;
  salt: string;
  hash: string;
  name?: string;
  lastName?: string;
  deactivated?: boolean;
}

async function passwordHash(password: string, salt: string) {
  const encoder = new TextEncoder();
  const key = await crypto.subtle.importKey('raw', encoder.encode(password), 'PBKDF2', false, ['deriveBits']);
  const bits = await crypto.subtle.deriveBits(
    { name: 'PBKDF2', hash: 'SHA-256', salt: encoder.encode(salt), iterations: 600_000 }, key, 256,
  );
  return btoa(String.fromCharCode(...new Uint8Array(bits)));
}

function currentAccount() {
  const email = sessionStorage.getItem(sessionKey);
  if (!email) return null;
  const stored = localStorage.getItem(accountKey(email));
  if (!stored) return null;
  const account: DemoAccount = JSON.parse(stored);
  if (account.deactivated) return null;
  return { email, account };
}

export function currentUser(): UserProfile | null {
  if (!useDemoAuth) return serverUser;
  const session = currentAccount();
  return session ? toProfile(session.email, session.account) : null;
}

function toProfile(email: string, account: DemoAccount): UserProfile {
  return {
    id: account.id,
    email,
    name: account.name ?? (email === DEMO_ADMIN.email ? DEMO_ADMIN.name : email.split('@')[0]),
    lastName: account.lastName ?? '',
  };
}

export async function updateProfile(name: string, lastName: string) {
  if (!useDemoAuth) return server.updateProfile(name, lastName);
  const session = currentAccount();
  if (!session || !name.trim()) throw new Error('Не удалось сохранить профиль.');
  const updated = { ...session.account, name: name.trim(), lastName: lastName.trim() };
  localStorage.setItem(accountKey(session.email), JSON.stringify(updated));
  return toProfile(session.email, updated);
}

export function getPasswordError(password: string) {
  if (!password.trim()) return 'Введите пароль';
  if (password.length < 8 || password.length > 100) return 'Пароль должен содержать от 8 до 100 символов.';
  return '';
}

export async function authenticate(mode: 'login' | 'register', inputEmail: string, password: string) {
  if (!useDemoAuth) {
    await server.authenticate(mode, inputEmail, password);
    return;
  }
  const email = inputEmail.trim().toLowerCase();
  const key = accountKey(email);
  if (mode === 'register') {
    const error = getPasswordError(password);
    if (error) throw new Error(error);
    const salt = crypto.randomUUID();
    const account: DemoAccount = { id: crypto.randomUUID(), salt, hash: await passwordHash(password, salt) };
    if (localStorage.getItem(key)) throw new Error('Эта почта уже зарегистрирована.');
    localStorage.setItem(key, JSON.stringify(account));
  } else {
    const stored = localStorage.getItem(key);
    const account: DemoAccount | null = stored ? JSON.parse(stored) : null;
    if (!account || account.deactivated || await passwordHash(password, account.salt) !== account.hash) {
      throw new Error('Неверная почта или пароль.');
    }
  }
  sessionStorage.setItem(sessionKey, email);
}

export async function logout() {
  if (!useDemoAuth) {
    await server.logout();
    serverUser = null;
    return;
  }
  sessionStorage.removeItem(sessionKey);
}

export async function previewDeactivation(user: UserProfile): Promise<DeactivationPlan> {
  return useDemoAuth ? getDeactivationPlan(user) : server.previewDeactivation(user.id);
}

export async function deactivateAccount(plan: DeactivationPlan): Promise<DeactivationPlan | null> {
  if (!useDemoAuth) {
    const updated = await server.deactivateAccount(plan);
    if (!updated) serverUser = null;
    return updated;
  }
  const session = currentAccount();
  if (!session || session.account.id !== plan.userId) throw new Error('Войдите в аккаунт.');
  const user = toProfile(session.email, session.account);
  const current = getDeactivationPlan(user);
  const confirmed = new Map(plan.transfers.map(t => [t.teamId, t.successor.userId]));
  if (current.blocked.length || current.transfers.length !== confirmed.size ||
      current.transfers.some(t => confirmed.get(t.teamId) !== t.successor.userId)) {
    return current;
  }
  const key = accountKey(user.email);
  localStorage.setItem(key, JSON.stringify({ ...session.account, deactivated: true }));
  try {
    leaveSharedTeams(user, current);
  } catch (error) {
    localStorage.setItem(key, JSON.stringify(session.account));
    throw error;
  }
  sessionStorage.removeItem(sessionKey);
  return null;
}

export async function changePassword(current: string, next: string): Promise<boolean> {
  if (!useDemoAuth) return server.changePassword(current, next);
  const session = currentAccount();
  if (!session) throw new Error('Войдите в аккаунт.');
  const error = getPasswordError(next);
  if (error) throw new Error(error);
  const { account, email } = session;
  if (await passwordHash(current, account.salt) !== account.hash) return false;

  const salt = crypto.randomUUID();
  const hash = await passwordHash(next, salt);
  const latest = currentAccount();
  if (!latest || latest.account.id !== account.id || latest.account.hash !== account.hash) {
    throw new Error('Данные аккаунта изменились. Попробуйте ещё раз.');
  }
  localStorage.setItem(accountKey(email), JSON.stringify({ ...latest.account, salt, hash }));
  return true;
}
