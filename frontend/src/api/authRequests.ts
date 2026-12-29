import { ApiError, getJson, request, requestJson } from './client';
import type { DeactivationPreviewDto, UserDto } from './dto';
import type { DeactivationPlan } from '../types';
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

export async function updateProfile(firstName: string, lastName: string) {
  const user = await requestJson<UserDto>('users/me', {
    method: 'PUT', body: { firstName: firstName.trim(), lastName: lastName.trim() || null },
  });
  return sessionUser(user);
}

export async function changePassword(currentPassword: string, newPassword: string) {
  try {
    await request('users/me/password', { method: 'PUT', body: { currentPassword, newPassword } });
    return true;
  } catch (error) {
    if (error instanceof ApiError && error.code === 'invalid_current_password') return false;
    throw error;
  }
}

export async function previewDeactivation(userId: string): Promise<DeactivationPlan> {
  const preview = await getJson<DeactivationPreviewDto>('users/me/deactivation-preview');
  if (preview.canDeactivate !== (preview.blockedTeams.length === 0)) {
    throw new ApiError(200, { message: 'Не удалось проверить возможность деактивации.' });
  }
  return {
    userId,
    blocked: preview.blockedTeams.map(team => ({ id: team.teamId, name: team.teamName })),
    transfers: preview.administratorTransfers.map(({ teamId, teamName, newAdministrator }) => ({
      teamId, name: teamName, successor: { userId: newAdministrator.id, email: newAdministrator.email },
    })),
  };
}

export async function deactivateAccount(plan: DeactivationPlan) {
  if (plan.blocked.length) return plan;
  if ((await fetchSession())?.id !== plan.userId) {
    throw new ApiError(401, { message: 'Сессия изменилась. Обновите страницу.' });
  }
  const administratorTransfers = Object.fromEntries(plan.transfers.map(t => [t.teamId, t.successor.userId]));
  try {
    await request('users/me/deactivate', { method: 'POST', body: { administratorTransfers } });
    return null;
  } catch (error) {
    if (error instanceof ApiError && error.status === 409 &&
        (error.code === 'deactivation_blocked' || error.code === 'deactivation_preview_changed')) {
      return previewDeactivation(plan.userId);
    }
    throw error;
  }
}
