import assert from 'node:assert/strict';
import test from 'node:test';
import { expectRequests, loadApi } from './helpers/requests.mjs';

const auth = await loadApi('authRequests');
const credentials = { email: 'user@example.org', password: ' test-password ' };
const user = { id: '1', email: credentials.email, firstName: null, lastName: null };

test('профиль отправляет отдельные поля и позволяет очистить фамилию', async t => {
  const body = { firstName: 'Нина', lastName: null };
  expectRequests(t, [['PUT', 'users/me', body, { ...user, ...body }]]);
  const profile = await auth.updateProfile(' Нина ', '  ');
  assert.equal(profile.name, 'Нина');
  assert.equal(profile.lastName, '');
});

test('смена пароля отличает неверный текущий пароль от конфликта', async t => {
  const body = { currentPassword: credentials.password, newPassword: 'new-password' };
  expectRequests(t, [
    ['PUT', 'users/me/password', body, { code: 'invalid_current_password' }, 400],
    ['PUT', 'users/me/password', body, {}, 409],
    ['PUT', 'users/me/password', body, undefined, 204],
  ]);
  const change = () => auth.changePassword(body.currentPassword, body.newPassword);
  assert.equal(await change(), false);
  await assert.rejects(change(), { status: 409 });
  assert.equal(await change(), true);
});

const previewPath = 'users/me/deactivation-preview';
const team = { teamId: 't1', teamName: 'Команда' };
const preview = {
  canDeactivate: true, blockedTeams: [],
  administratorTransfers: [{ ...team, newAdministrator: { ...user, id: '2', email: 'next@example.org' } }],
};

test('при изменении состава требуется повторное подтверждение, блокировка запрещает отправку', async t => {
  expectRequests(t, [
    ['GET', previewPath, undefined, preview],
    ['GET', 'users/me', undefined, user],
    ['POST', 'users/me/deactivate', { administratorTransfers: { t1: '2' } }, { code: 'deactivation_blocked' }, 409],
    ['GET', previewPath, undefined, { canDeactivate: false, blockedTeams: [team], administratorTransfers: [] }],
  ]);
  const plan = await auth.previewDeactivation(user.id);
  assert.equal(plan.transfers[0].successor.email, 'next@example.org');
  const blocked = await auth.deactivateAccount(plan);
  assert.deepEqual(blocked.blocked, [{ id: 't1', name: 'Команда' }]);
  assert.equal(await auth.deactivateAccount(blocked), blocked);
});

test('смена аккаунта после предпросмотра отменяет деактивацию', async t => {
  expectRequests(t, [
    ['GET', previewPath, undefined, preview],
    ['GET', 'users/me', undefined, { ...user, id: '3' }],
  ]);
  const plan = await auth.previewDeactivation(user.id);
  await assert.rejects(auth.deactivateAccount(plan), { status: 401 });
});

test('ошибка поля регистрации и неполный профиль не открывают сессию', async t => {
  expectRequests(t, [
    ['POST', 'auth/register', credentials, { message: 'Проверьте данные', errors: { email: ['Некорректная почта'] } }, 400],
    ['GET', 'users/me', undefined, {}],
  ]);
  await assert.rejects(auth.authenticate('register', credentials.email, credentials.password), /Некорректная почта/);
  await assert.rejects(auth.fetchSession(), { code: 'invalid_profile' });
});

test('регистрация открывает сессию, профиль без имени использует часть почты', async t => {
  expectRequests(t, [
    ['POST', 'auth/register', credentials, user, 201],
    ['GET', 'users/me', undefined, user],
    ['POST', 'auth/logout', undefined, undefined, 204],
    ['GET', 'users/me', undefined, undefined, 401],
  ]);
  const profile = await auth.authenticate('register', ' user@example.org ', credentials.password);
  assert.deepEqual(profile, { id: '1', email: user.email, name: 'user', lastName: '' });
  assert.deepEqual(await auth.fetchSession(), profile);
  await auth.logout();
  assert.equal(await auth.fetchSession(), null);
});

test('ошибка пароля, повторный вход и выход после истечения сессии', async t => {
  expectRequests(t, [
    ['POST', 'auth/login', credentials, undefined, 401],
    ['POST', 'auth/login', credentials, { ...user, firstName: 'Иван', lastName: 'Иванов' }],
    ['POST', 'auth/logout', undefined, undefined, 401],
  ]);
  const login = () => auth.authenticate('login', credentials.email, credentials.password);
  await assert.rejects(login(), /Неверная почта или пароль/);
  assert.deepEqual(await login(), { id: '1', email: user.email, name: 'Иван', lastName: 'Иванов' });
  await auth.logout();
});

test('конфликт регистрации и сбои сервера доходят до интерфейса', async t => {
  expectRequests(t, [
    ['POST', 'auth/register', credentials, { message: 'Почта занята' }, 409],
    ['GET', 'users/me', undefined, undefined, 502],
    ['POST', 'auth/logout', undefined, undefined, 500],
  ]);
  await assert.rejects(auth.authenticate('register', credentials.email, credentials.password), { status: 409, message: 'Почта занята' });
  await assert.rejects(auth.fetchSession(), { status: 502 });
  await assert.rejects(auth.logout(), { status: 500 });
});
