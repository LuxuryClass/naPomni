const API_BASE_URL = '/api';

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  signal?: AbortSignal;
}

interface ApiErrorDto {
  code?: string;
  message?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly status: number;
  readonly code?: string;
  readonly errors?: Record<string, string[]>;

  constructor(status: number, details: ApiErrorDto = {}) {
    super(details.message || `Ошибка запроса к API (HTTP ${status})`);
    this.name = 'ApiError';
    this.status = status;
    this.code = details.code;
    this.errors = details.errors;
  }
}

function parseError(text: string): ApiErrorDto {
  try {
    const data = JSON.parse(text);
    const errors: Record<string, string[]> = {};
    for (const [field, value] of Object.entries(data?.errors ?? {})) {
      if (typeof value === 'string') errors[field] = [value];
      else if (Array.isArray(value) && value.every(item => typeof item === 'string')) errors[field] = value;
    }
    return {
      code: typeof data?.code === 'string' ? data.code : undefined,
      message: typeof data?.message === 'string' ? data.message : undefined,
      errors: Object.keys(errors).length ? errors : undefined,
    };
  } catch {
    // Сохраняем HTTP-статус
    return {};
  }
}

export async function request(path: string, { method = 'GET', body, signal }: RequestOptions = {}) {
  const headers = new Headers({ Accept: 'application/json' });
  if (body !== undefined) headers.set('Content-Type', 'application/json');

  const response = await fetch(`${API_BASE_URL}/${path.replace(/^\/+/, '')}`, {
    method,
    headers,
    credentials: 'same-origin',
    body: JSON.stringify(body),
    signal,
  });

  if (!response.ok) throw new ApiError(response.status, parseError(await response.text()));
  return response;
}

export async function requestJson<T>(path: string, options?: RequestOptions): Promise<T> {
  const response = await request(path, options);
  return response.json();
}

export function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  return requestJson<T>(path, { signal });
}
