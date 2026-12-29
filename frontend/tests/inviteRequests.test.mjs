import assert from 'node:assert/strict';
import test from 'node:test';
import { expectRequests, loadApi } from './helpers/requests.mjs';

const api = await loadApi('inviteRequests');
const path = 'teams/t1/invite';
const active = { teamId: 't1', status: 'Active', token: 'test-token', expiresAt: '2027-01-08T12:00:00Z' };
const team = { teamId: 't1', name: 'Разработка', icon: null, color: null };

test('просмотр ссылки не заменяет её, создание и отзыв выполняются отдельно', async t => {
  const none = { teamId: 't1', status: 'None', token: null, expiresAt: null };
  const expired = { ...active, status: 'Expired', token: null };
  expectRequests(t, [
    ['GET', path, undefined, expired],
    ['POST', path, undefined, active, 201],
    ['GET', path, undefined, active],
    ['DELETE', path, undefined, undefined, 204],
    ['GET', path, undefined, none],
  ]);
  assert.deepEqual(await api.fetchInvite('t1'), expired);
  assert.deepEqual(await api.createInvite('t1'), active);
  assert.deepEqual(await api.fetchInvite('t1'), active);
  await api.revokeInvite('t1');
  assert.deepEqual(await api.fetchInvite('t1'), none);
});

test('предпросмотр и вступление передают токен в теле отдельных запросов', async t => {
  const body = { token: active.token };
  expectRequests(t, [
    ['POST', 'invites/preview', body, team],
    ['POST', 'teams/t1/join', body, { ...team, role: 'Member' }],
    ['POST', 'teams/t1/join', body, undefined, 404],
  ]);
  const preview = await api.previewInvite(active.token);
  assert.deepEqual(preview, { id: 't1', name: team.name });
  assert.equal(await api.joinTeam(preview.id, active.token), preview.id);
  await assert.rejects(api.joinTeam(preview.id, active.token), { status: 404 });
});

test('недоступная ссылка отличается от отсутствия прав и ошибки сети', async t => {
  expectRequests(t, [
    ['GET', path, undefined, { code: 'invite_token_unavailable' }, 409],
    ['GET', path, undefined, undefined, 403],
    ['GET', path, undefined, undefined, 502],
  ]);
  assert.equal((await api.fetchInvite('t1')).status, 'Unavailable');
  await assert.rejects(api.fetchInvite('t1'), { status: 403 });
  await assert.rejects(api.fetchInvite('t1'), { status: 502 });
});
