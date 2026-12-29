import assert from 'node:assert/strict';
import test from 'node:test';
import { ApiError, getJson, request, requestJson } from '../src/api/client.ts';

test('JSON-запрос передаёт тело и cookie текущего сайта', async t => {
  const body = { occurrenceDate: '2026-12-29', version: 3 };
  t.mock.method(globalThis, 'fetch', async (url, options) => {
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
    new Response(null, { status: method === 'DELETE' ? 204 : 202 }));
  assert.equal((await request('reminders/2', { method: 'DELETE' })).status, 204);
  assert.equal((await request('deliveries/1/retry', { method: 'POST' })).status, 202);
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
