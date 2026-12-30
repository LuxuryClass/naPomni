import assert from 'node:assert/strict';
import test from 'node:test';
import { fileURLToPath } from 'node:url';
import { build } from 'vite';
import { ApiError, getJson, request, requestJson } from '../src/api/client.ts';

test('сборка с отдельным API отправляет CSRF, вход и проверку сессии с cookie на один адрес', async t => {
  const [{ output }] = await build({
    configFile: false, envDir: false, logLevel: 'silent',
    define: { 'import.meta.env.VITE_API_BASE_URL': JSON.stringify('https://api.example.com/api/') },
    build: {
      write: false,
      lib: { entry: fileURLToPath(new URL('../src/api/authRequests.ts', import.meta.url)), formats: ['es'] },
    },
  });
  const auth = await import('data:text/javascript;base64,' + Buffer.from(output[0].code).toString('base64'));
  const calls = [];
  t.mock.method(globalThis, 'fetch', async (url, options) => {
    calls.push([url, options.method, options.credentials, options.headers.get('X-CSRF-Token')]);
    return Response.json(url.endsWith('/csrf') ? { token: 'csrf' } : { id: '1', email: 'test@example.com' });
  });
  await auth.authenticate('login', 'test@example.com', 'test-password');
  await auth.fetchSession();
  assert.deepEqual(calls, [
    ['https://api.example.com/api/auth/csrf', 'GET', 'include', null],
    ['https://api.example.com/api/auth/login', 'POST', 'include', 'csrf'],
    ['https://api.example.com/api/users/me', 'GET', 'include', null],
  ]);
});

test('JSON-запрос передаёт тело и cookie текущего сайта', async t => {
  const body = { occurrenceDate: '2026-12-29', version: 3 };
  t.mock.method(globalThis, 'fetch', async (url, options) => {
    if (url === '/api/auth/csrf') {
      assert.equal(options.method, 'GET');
      assert.equal(options.credentials, 'same-origin');
      assert.equal(options.headers.has('X-CSRF-Token'), false);
      assert.equal(options.body, undefined);
      return Response.json({ token: 'token-1' });
    }
    assert.equal(options.headers.get('X-CSRF-Token'), 'token-1');
    assert.equal(url, '/api/teams/1/reminders/2/complete');
    assert.equal(options.credentials, 'same-origin');
    assert.equal(options.method, 'POST');
    assert.equal(options.headers.get('Content-Type'), 'application/json');
    assert.deepEqual(JSON.parse(options.body), body);
    return Response.json({ version: 4 });
  });
  const result = await requestJson('/teams/1/reminders/2/complete', { method: 'POST', body });
  assert.equal(result.version, 4);
});

test('запрос без тела ответа поддерживает 202 и 204', async t => {
  t.mock.method(globalThis, 'fetch', async (_, { method }) =>
    method === 'GET' ? Response.json({ token: 'test' }) : new Response(null, { status: method === 'DELETE' ? 204 : 202 }));
  assert.equal((await request('reminders/2', { method: 'DELETE' })).status, 204);
  assert.equal((await request('deliveries/1/retry', { method: 'POST' })).status, 202);
});

test('если сервер не вернул токен, изменение не отправляется', async t => {
  const fetch = t.mock.method(globalThis, 'fetch', async () => Response.json({ token: '' }));
  await assert.rejects(request('teams/1', { method: 'PATCH' }), { code: 'invalid_csrf_token' });
  assert.deepEqual(fetch.mock.calls.map(call => call.arguments[0]), ['/api/auth/csrf']);
});

test('после отказа CSRF повторная попытка пользователя получает свежий токен', async t => {
  let count = 0;
  t.mock.method(globalThis, 'fetch', async (url, { headers }) => {
    if (url === '/api/auth/csrf') return Response.json({ token: String(++count) });
    if (headers.get('X-CSRF-Token') === '1') return Response.json({ code: 'csrf_invalid' }, { status: 400 });
    assert.equal(headers.get('X-CSRF-Token'), '2');
    return new Response(null, { status: 204 });
  });
  const save = () => request('teams/1', { method: 'PUT' });
  await assert.rejects(save(), { status: 400, code: 'csrf_invalid' });
  assert.equal((await save()).status, 204);
});

test('при конфликте сохраняются статус, код и сообщение сервера', async t => {
  const details = { code: 'reminder_version_conflict', message: 'Версия изменилась' };
  t.mock.method(globalThis, 'fetch', async () => Response.json(details, { status: 409 }));
  await assert.rejects(getJson('reminders'), { status: 409, ...details });
});

test('ошибки валидации сохраняются по полям', async t => {
  t.mock.method(globalThis, 'fetch', async () =>
    Response.json({ errors: { Title: ['Введите название'], Date: 'Проверьте дату' } }, { status: 400 }));
  await assert.rejects(getJson('reminders'), {
    status: 400, message: 'Введите название', errors: { Title: ['Введите название'], Date: ['Проверьте дату'] },
  });
});

test('пустой ответ 401 отличается от ошибки сети и некорректного JSON', async t => {
  const fetch = t.mock.method(globalThis, 'fetch', async () => new Response(null, { status: 401 }));
  await assert.rejects(getJson('reminders'), e => e instanceof ApiError && e.status === 401);
  fetch.mock.mockImplementation(async () => { throw new TypeError('offline'); });
  await assert.rejects(getJson('reminders'), { status: 0, code: 'network_error' });
  fetch.mock.mockImplementation(async () => new Response('<html></html>'));
  await assert.rejects(getJson('reminders'), { code: 'invalid_json' });
});

test('отмена запроса не превращается в ошибку сети', async t => {
  t.mock.method(globalThis, 'fetch', async (_, { signal }) => signal.throwIfAborted());
  await assert.rejects(getJson('reminders', AbortSignal.abort()), { name: 'AbortError' });
});
