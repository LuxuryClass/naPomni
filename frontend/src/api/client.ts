const API_BASE_URL = '/api';

export class ApiError extends Error {
  constructor(readonly status: number) {
    super(`Ошибка запроса к API (HTTP ${status})`);
    this.name = 'ApiError';
  }
}

export async function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(`${API_BASE_URL}/${path.replace(/^\/+/, '')}`, {
    headers: { Accept: 'application/json' },
    signal,
  });

  if (!response.ok) throw new ApiError(response.status);
  return response.json();
}
