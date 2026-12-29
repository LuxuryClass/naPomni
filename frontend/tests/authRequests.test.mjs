import assert from 'node:assert/strict';
import test from 'node:test';
import { expectRequests, loadApi } from './helpers/requests.mjs';

const auth = await loadApi('authRequests');
const credentials = { email: 'user@example.org', password: ' test-password ' };
const user = { id: '1', email: credentials.email, firstName: null, lastName: null };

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
