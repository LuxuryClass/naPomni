import { useEffect, useState } from 'react';

type Result<T> =
  | { loading: true }
  | { loading: false; ok: true; data: T }
  | { loading: false; ok: false; error: unknown };

// Передавайте стабильную функцию загрузки. При её смене предыдущий запрос устаревает.
export function useAsync<T>(load: (signal: AbortSignal) => Promise<T>) {
  const [attempt, setAttempt] = useState(0);
  const [result, setResult] = useState<{
    load: typeof load;
    attempt: number;
    value: Result<T>;
  }>();

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    function finish(value: Result<T>) {
      if (!signal.aborted) setResult({ load, attempt, value });
    }
    load(signal).then(
      data => finish({ loading: false, ok: true, data }),
      error => finish({ loading: false, ok: false, error }),
    );
    return () => controller.abort();
  }, [load, attempt]);

  const state: Result<T> = result?.load === load && result.attempt === attempt
    ? result.value : { loading: true };
  return { state, reload: () => setAttempt(value => value + 1) };
}
