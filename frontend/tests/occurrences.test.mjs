import assert from 'node:assert/strict';
import { registerHooks } from 'node:module';
import test from 'node:test';

const hooks = registerHooks({
  resolve(specifier, context, next) {
    return next(specifier.startsWith('../') && !specifier.endsWith('.ts') ? specifier + '.ts' : specifier, context);
  },
});
const { expandReminder } = await import('../src/api/demoSchedule.ts');
hooks.deregister();

const now = new Date('2026-01-31T12:00:00');
const schedule = {
  reminderId: 'r1', teamId: 'team', title: 'Отчёт', description: '', version: 1,
  startLocal: '2026-01-31T09:00:00', timeZoneId: Intl.DateTimeFormat().resolvedOptions().timeZone,
  repeatUnit: 'Month', repeatEvery: 1, nextFireAt: null,
};

test('после короткого февраля повторение возвращается на 31 число', () => {
  const rows = expandReminder(schedule, [], now);
  assert.deepEqual(rows.map(row => row.occurrenceDate), ['2026-01-31', '2026-02-28', '2026-03-31']);
  assert.equal(rows[0].nextFireAt, rows[1].scheduledAt);
});

test('годовая серия сохраняет 29 февраля в високосном году', () => {
  const rows = expandReminder({ ...schedule, startLocal: '2024-02-29T09:00:00', repeatUnit: 'Year' }, [], now);
  assert.deepEqual(rows.map(row => row.occurrenceDate), ['2026-02-28', '2027-02-28', '2028-02-29']);
});

test('после редактирования отметка остаётся только у своей даты', () => {
  const rows = expandReminder(schedule, [], now);
  rows[1].completedAt = now.toISOString();
  rows[1].status = 'Completed';
  const edited = expandReminder({ ...schedule, title: 'План', version: 2 }, rows, now);
  assert.equal(new Set(edited.map(row => row.id)).size, 3);
  assert.deepEqual(edited.map(row => row.status), ['Pending', 'Completed', 'Pending']);
  assert.ok(edited.every(row => row.version === 2 && row.title === 'План'));
});

test('разовое напоминание становится просроченным только на следующий день', () => {
  const once = { ...schedule, repeatUnit: null, repeatEvery: null };
  const rows = expandReminder(once, [], now);
  assert.equal(rows.length, 1);
  assert.equal(rows[0].status, 'Pending');
  assert.equal(expandReminder(once, [], new Date('2026-02-01T00:00:00'))[0].status, 'Overdue');
});
