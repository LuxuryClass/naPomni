import { ApiError, getJson, request, requestJson } from './client';
import type { UserDto } from './dto';
import { mapUser } from './mappers';

function sessionUser(data: UserDto) {
  if (typeof data?.id !== 'string' || !data.id || typeof data.email !== 'string' || !data.email.trim()) {
    throw new ApiError(200, { code: 'invalid_profile', message: 'Сервер не вернул данные аккаунта.' });
  }
  return mapUser(data);
}

export async function fetchSession(signal?: AbortSignal) {
  try {
    return sessionUser(await getJson<UserDto>('users/me', signal));
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) return null;
    throw error;
  }
}

export async function authenticate(mode: 'login' | 'register', email: string, password: string) {
  try {
    const user = await requestJson<UserDto>(`auth/${mode}`, {
      method: 'POST', body: { email: email.trim(), password },
    });
    return sessionUser(user);
  } catch (error) {
    if (error instanceof ApiError && error.status === 400 && error.errors) {
      const message = Object.values(error.errors).flat().find(Boolean);
      if (message) throw new Error(message);
    }
    if (error instanceof ApiError && error.status === 401 && mode === 'login') {
      throw new Error('Неверная почта или пароль.');
    }
    throw error;
  }
}

export async function logout() {
  try {
    await request('auth/logout', { method: 'POST' });
  } catch (error) {
    if (!(error instanceof ApiError && error.status === 401)) throw error;
  }
}
