import assert from 'node:assert/strict';
import test from 'node:test';
import { expectRequests, loadApi } from './helpers/requests.mjs';

const { monthStart, loadCalendar, calendarItems } = await loadApi('reminderCalendar');
const december = new Date(2026, 11, 31);
const first = { reminderId: 'schedule', occurrenceDate: '2026-12-30', status: 'Completed' };
const second = { ...first, occurrenceDate: '2027-01-01', status: 'Pending' };

test('календарь на границе года не дублирует архив и сохраняет статусы отдельных повторений', async t => {
  expectRequests(t, [
    ['GET', 'reminders/archive', undefined, [first]],
    ['GET', 'reminders/calendar?year=2026&month=12', undefined, [first]],
    ['GET', 'reminders/calendar?year=2027&month=1', undefined, [second]],
  ]);
  const { signal } = new AbortController();
  const data = await loadCalendar([monthStart(december), monthStart(december, 1)], signal);
  assert.deepEqual(calendarItems(data).map(row => [row.id, row.status]), [
    ['schedule:2026-12-30', 'Completed'], ['schedule:2027-01-01', 'Pending'],
  ]);
});

test('при прокрутке повторно не загружаются архив и уже открытые месяцы', async t => {
  expectRequests(t, [['GET', 'reminders/calendar?year=2027&month=1', undefined, [second]]]);
  const cached = { months: new Map([[monthStart(december), []]]), archive: [] };
  const january = monthStart(december, 1);
  const result = await loadCalendar([monthStart(december), january, january], new AbortController().signal, cached);
  assert.equal(result.months.size, 2);
  assert.equal(calendarItems(result)[0].occurrenceDate, second.occurrenceDate);
});
