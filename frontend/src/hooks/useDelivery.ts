import { useEffect, useState } from 'react';
import { errorMessage } from '../api/client';
import { fetchOccurrenceDelivery } from '../api/occurrences';
import { retryDelivery } from '../api/reminderRequests';
import type { ReminderOccurrence } from '../types';

const pollInterval = 5000;
const pollDuration = 120000;

export function useDelivery(reminder: ReminderOccurrence) {
  const { teamId, reminderId, occurrenceDate, scheduledAt, status } = reminder;
  const [delivery, setDelivery] = useState(reminder.lastDelivery);
  const [error, setError] = useState('');
  const [retrying, setRetrying] = useState(false);
  const [checking, setChecking] = useState(true);
  const [revision, setRevision] = useState(0);

  function refresh() {
    setError('');
    setChecking(true);
    setRevision(value => value + 1);
  }

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    let timer: ReturnType<typeof setTimeout>;
    const due = Date.parse(scheduledAt);
    const stopAt = Math.max(Date.now(), due) + pollDuration;

    async function check() {
      try {
        const latest = await fetchOccurrenceDelivery(teamId, reminderId, occurrenceDate, signal);
        if (signal.aborted) return;
        setDelivery(latest);
        setError('');
        const now = Date.now();
        const processing = latest?.status === 'Pending' || latest?.status === 'Sending';
        const expected = !latest && status !== 'Completed' && now < due + pollDuration;
        if ((processing || expected) && now < stopAt) {
          const delay = processing ? pollInterval : Math.max(pollInterval, due - now + 1000);
          // Не передаём в setTimeout даты за пределами 32-битного интервала.
          if (delay <= 2147483647) timer = setTimeout(check, delay);
        }
      } catch (reason) {
        if (!signal.aborted) setError(errorMessage(reason, 'Не удалось проверить доставку.'));
      } finally {
        if (!signal.aborted) setChecking(false);
      }
    }

    void check();
    return () => {
      controller.abort();
      clearTimeout(timer);
    };
  }, [teamId, reminderId, occurrenceDate, scheduledAt, status, revision]);

  async function retry() {
    if (retrying || checking || delivery?.status !== 'Failed') return;
    setRetrying(true);
    try {
      await retryDelivery(teamId, delivery.deliveryId);
      setDelivery({ ...delivery, status: 'Pending', lastError: null });
      refresh();
    } catch (reason) {
      // Даже при потере ответа сервер мог принять запрос. Сначала проверяем статус.
      setError(errorMessage(reason, 'Не удалось повторить отправку.'));
    } finally {
      setRetrying(false);
    }
  }

  return { delivery, error, checking, retrying, retry, refresh };
}
