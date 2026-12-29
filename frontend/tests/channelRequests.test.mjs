import assert from 'node:assert/strict';
import test from 'node:test';
import { expectRequests, loadApi } from './helpers/requests.mjs';

const api = await loadApi('channelRequests');
const path = 'teams/team/channels';
const binding = { bindingId: 'b1', kind: 'Connect', expiresAt: '2027-01-02T10:00:00Z' };
const pending = { ...binding, targetId: null, status: 'Pending', errorMessage: null };
const link = 'https://example.org/bot';
const chat = { channelTargetId: 'c1', type: 'Telegram', title: 'Отчёты', chatLink: null, errorMessage: null };

test('подключение чата от создания ссылки до появления в списке', async t => {
  expectRequests(t, [
    ['GET', path, undefined, []],
    ['GET', path + '/bindings/current', undefined, undefined, 204],
    ['POST', path + '/bindings', undefined, { ...binding, link }, 201],
    ['GET', path + '/bindings/current', undefined, pending],
    ['GET', path + '/bindings/b1', undefined, { ...pending, status: 'Completed', targetId: 'c1' }],
    ['GET', path, undefined, [chat]],
  ]);
  assert.deepEqual(await api.fetchTeamChannels('team'), []);
  assert.equal(await api.fetchCurrentBinding('team'), null);
  const created = await api.startBinding('team');
  assert.equal(created.link, link);
  assert.deepEqual(await api.fetchCurrentBinding('team'), pending);
  const status = await api.fetchBindingStatus('team', created.bindingId);
  assert.equal(status.status, 'Completed');
  assert.deepEqual(await api.fetchTeamChannels('team'), [chat]);
});

test('замена, отмена привязки, переподключение и отключение используют разные маршруты', async t => {
  expectRequests(t, [
    ['POST', path + '/c1/replacement', undefined, { ...binding, link, kind: 'Replace' }, 201],
    ['DELETE', path + '/bindings/b1', undefined, undefined, 204],
    ['POST', path + '/c1/reconnection', undefined, { ...binding, link, kind: 'Reconnect' }, 201],
    ['DELETE', path + '/c1', undefined, undefined, 204],
  ]);
  const replacement = await api.startReplacement('team', 'c1');
  assert.equal(replacement.kind, 'Replace');
  await api.cancelBinding('team', replacement.bindingId);
  assert.equal((await api.startReconnection('team', 'c1')).kind, 'Reconnect');
  await api.disconnectChat('team', 'c1');
});

test('ошибки авторизации, прав и отсутствующей привязки сохраняют HTTP-статус', async t => {
  expectRequests(t, [
    ['POST', path + '/bindings', undefined, undefined, 401],
    ['GET', path + '/bindings/current', undefined, undefined, 403],
    ['GET', path + '/bindings/b1', undefined, undefined, 404],
  ]);
  await assert.rejects(api.startBinding('team'), { status: 401 });
  await assert.rejects(api.fetchCurrentBinding('team'), { status: 403 });
  await assert.rejects(api.fetchBindingStatus('team', 'b1'), { status: 404 });
});
