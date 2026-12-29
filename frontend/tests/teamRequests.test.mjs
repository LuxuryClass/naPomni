import assert from 'node:assert/strict';
import test from 'node:test';
import { expectRequests, loadApi } from './helpers/requests.mjs';

const api = await loadApi('teamRequests');
const draft = { name: 'Тест команды', color: '#00B74E', icon: 'rocket' };
const admin = { ...draft, teamId: 't1', role: 'Admin' };

test('смена роли и исключение адресованы конкретному участнику команды', async t => {
  const member = 'teams/t1/members/u2';
  expectRequests(t, [
    ['PUT', member + '/role', { role: 'Admin' }, undefined, 204],
    ['PUT', member + '/role', { role: 'Member' }, undefined, 204],
    ['DELETE', member, undefined, undefined, 204],
  ]);
  await api.changeMemberRole('t1', 'u2', 'Admin');
  await api.changeMemberRole('t1', 'u2', 'Member');
  await api.removeMember('t1', 'u2');
});

test('сервер сообщает о последнем администраторе и утрате прав', async t => {
  const member = 'teams/t1/members/u1';
  expectRequests(t, [
    ['PUT', member + '/role', { role: 'Member' }, { code: 'team_last_administrator' }, 409],
    ['DELETE', member, undefined, undefined, 403],
  ]);
  await assert.rejects(api.changeMemberRole('t1', 'u1', 'Member'), { status: 409, code: 'team_last_administrator' });
  await assert.rejects(api.removeMember('t1', 'u1'), { status: 403 });
});

test('новый аккаунт получает пустой список, после создания сохраняются роль и оформление', async t => {
  expectRequests(t, [
    ['GET', 'teams', undefined, []],
    ['POST', 'teams', draft, admin, 201],
    ['GET', 'teams', undefined, [admin]],
  ]);
  assert.deepEqual(await api.fetchTeams(), []);
  const team = await api.createTeam({ ...draft, name: ' Тест команды ' });
  assert.deepEqual(team, { ...draft, id: 't1', role: 'Admin', short: 'ТК' });
  assert.deepEqual(await api.fetchTeams(), [team]);
});

test('редактирование сбрасывает значок, удаление принимает ответ без тела', async t => {
  const settings = { name: 'Разработка', color: draft.color, icon: null };
  expectRequests(t, [
    ['PUT', 'teams/t1', settings, { ...admin, ...settings }],
    ['DELETE', 'teams/t1', undefined, undefined, 204],
  ]);
  const team = await api.updateTeam('t1', { name: settings.name, color: draft.color });
  assert.equal(team.icon, undefined);
  assert.equal(team.short, 'Р');
  await api.deleteTeam(team.id);
});

test('участник может получить состав и выйти, отказ удаления сохраняет статус 403', async t => {
  const members = [{ userId: 'u1', role: 'Member', email: 'member@example.org' }];
  expectRequests(t, [
    ['GET', 'teams/t1/members', undefined, members],
    ['DELETE', 'teams/t1', undefined, undefined, 403],
    ['POST', 'teams/t1/leave', undefined, undefined, 204],
  ]);
  assert.deepEqual(await api.fetchMembers('t1'), members);
  await assert.rejects(api.deleteTeam('t1'), { status: 403 });
  await api.leaveTeam('t1');
});

test('ошибка загрузки команд не подменяется демоданными', async t => {
  expectRequests(t, [['GET', 'teams', undefined, undefined, 502]]);
  await assert.rejects(api.fetchTeams(), { status: 502 });
});
