import assert from 'node:assert/strict';
import { registerHooks } from 'node:module';
import test from 'node:test';

const hooks = registerHooks({
  resolve(specifier, context, next) {
    return next(specifier.startsWith('.') && !specifier.endsWith('.ts') ? specifier + '.ts' : specifier, context);
  },
});
const api = await import('../src/api/reminderRequests.ts');
const { fetchDayReminders, fetchCalendar, fetchArchive } = await import('../src/api/occurrences.ts');
hooks.deregister();

const settings = {
  title: 'Отчёт', description: '', startLocal: '2026-12-01T10:00:00',
  timeZoneId: 'Europe/Moscow', repeatUnit: 'Week', repeatEvery: 1,
};
const draft = { ...settings, teamId: 'team' };
const reminder = {
  ...draft, reminderId: 'r1', version: 3, nextFireAt: null, description: null,
  authorLastName: 'Иванов', authorFirstName: 'Иван', authorEmail: 'demo@example.org',
};
const occurrence = {
  ...reminder, occurrenceDate: '2026-12-08', scheduledAt: '2026-12-08T07:00:00Z',
  status: 'Pending', completedAt: null, lastDelivery: null,
};

function expectRequests(t, expected) {
  t.mock.method(globalThis, 'fetch', async (url, options) => {
    const [method, path, body, result, status = 200] = expected.shift();
    assert.equal(url, '/api/' + path);
    assert.equal(options.method, method);
    assert.equal(options.credentials, 'same-origin');
    assert.deepEqual(options.body && JSON.parse(options.body), body);
    return result === undefined ? new Response(null, { status }) : Response.json(result, { status });
  });
  t.after(() => assert.equal(expected.length, 0));
}

test('расписание команды, создание, чтение, обновление версии и удаление', async t => {
  const path = 'teams/team/reminders';
  expectRequests(t, [
    ['GET', path, undefined, [reminder]],
    ['POST', path, settings, reminder, 201],
    ['GET', path + '/r1', undefined, reminder],
    ['PUT', path + '/r1', { ...settings, version: 3 }, { ...reminder, version: 4 }],
    ['DELETE', path + '/r1', undefined, undefined, 204],
  ]);
  const [row] = await api.fetchTeamReminders('team');
  assert.equal(row.description, '');
  assert.equal(row.authorName, 'Иванов Иван');
  const created = await api.createReminder(draft);
  assert.deepEqual(await api.fetchReminder(created), row);
  const updated = await api.updateReminder(row, draft);
  assert.equal(updated.version, 4);
  await api.deleteReminder(updated);
});

test('день, календарь и архив одной или всех команд', async t => {
  expectRequests(t, [
    ['GET', 'reminders?date=2026-12-08', undefined, [occurrence]],
    ['GET', 'reminders/calendar?year=2026&month=12&teamId=team', undefined, [occurrence]],
    ['GET', 'reminders/calendar?year=2026&month=12', undefined, []],
    ['GET', 'reminders/archive?teamId=team', undefined, []],
    ['GET', 'reminders/archive', undefined, []],
  ]);
  const date = new Date(2026, 11, 8);
  const rows = await fetchDayReminders(date);
  assert.equal(rows[0].id, 'r1:2026-12-08');
  assert.deepEqual(await fetchCalendar(date, 'team'), rows);
  await fetchCalendar(date);
  await fetchArchive('team');
  await fetchArchive();
});

test('статус меняется для указанной даты, повтор доставки принимает пустой ответ 202', async t => {
  const body = { occurrenceDate: '2026-12-08', version: 3 };
  expectRequests(t, [
    ['POST', 'teams/team/reminders/r1/complete', body, { ...occurrence, status: 'Completed' }],
    ['POST', 'teams/team/reminders/r1/reopen', body, occurrence],
    ['POST', 'teams/team/deliveries/d1/retry', undefined, undefined, 202],
  ]);
  const completed = await api.setCompletion(occurrence, true);
  assert.equal(completed.status, 'Completed');
  assert.equal((await api.setCompletion(completed, false)).status, 'Pending');
  await api.retryDelivery('team', 'd1');
});

test('нет сессии и конфликт версии не подменяются демоданными', async t => {
  expectRequests(t, [
    ['GET', 'reminders/archive', undefined, undefined, 401],
    ['PUT', 'teams/team/reminders/r1', { ...settings, version: 3 }, { code: 'version_conflict' }, 409],
  ]);
  await assert.rejects(fetchArchive(), { status: 401 });
  await assert.rejects(api.updateReminder(reminder, draft), { status: 409, code: 'version_conflict' });
});
