import type { ApiErrorDto } from './dto';

const API_BASE_URL = import.meta.env?.VITE_API_BASE_URL?.trim().replace(/\/+$/, '') || '/api';
const credentials = /^(?:https?:)?\/\//i.test(API_BASE_URL) ? 'include' : 'same-origin';
const TIMEOUT_MS = 15_000;

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  signal?: AbortSignal;
}

function defaultMessage(status: number) {
  switch (status) {
    case 0: return 'Сервер недоступен. Проверьте подключение и повторите попытку.';
    case 400: return 'Проверьте введённые данные.';
    case 401: return 'Войдите в аккаунт.';
    case 403: return 'Недостаточно прав для этого действия.';
    case 404: return 'Запрошенные данные не найдены.';
    case 409: return 'Данные изменились. Обновите их и повторите попытку.';
    case 429: return 'Слишком много запросов. Попробуйте позже.';
    default: return status >= 500 ? 'Ошибка сервера. Попробуйте позже.' : `Ошибка запроса (HTTP ${status}).`;
  }
}

export class ApiError extends Error {
  readonly status: number;
  readonly code?: string;
  readonly errors?: Record<string, string[]>;

  constructor(status: number, details: ApiErrorDto = {}) {
    const fieldError = Object.values(details.errors ?? {}).flat()[0];
    super(details.message || fieldError || defaultMessage(status));
    this.name = 'ApiError';
    this.status = status;
    this.code = details.code;
    this.errors = details.errors;
  }
}

export function errorMessage(error: unknown, fallback: string) {
  return error instanceof ApiError ? error.message : fallback;
}

function connectionError(error: unknown) {
  if (error instanceof DOMException && error.name === 'TimeoutError') {
    return new ApiError(0, { code: 'timeout', message: 'Сервер не ответил вовремя. Повторите попытку.' });
  }
  return new ApiError(0, { code: 'network_error' });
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
  // Токен привязан к текущей сессии. Не сохраняем его между изменениями.
  if (method !== 'GET') {
    const data = await getJson<{ token: string }>('auth/csrf', signal);
    if (typeof data?.token !== 'string' || !data.token.trim()) {
      throw new ApiError(200, { code: 'invalid_csrf_token', message: 'Сервер не вернул CSRF-токен.' });
    }
    headers.set('X-CSRF-Token', data.token);
  }

  const payload = JSON.stringify(body);
  const timeout = AbortSignal.timeout(TIMEOUT_MS);
  try {
    const response = await fetch(`${API_BASE_URL}/${path.replace(/^\/+/, '')}`, {
      method,
      headers,
      credentials,
      body: payload,
      signal: signal ? AbortSignal.any([signal, timeout]) : timeout,
    });
    if (!response.ok) throw new ApiError(response.status, parseError(await response.text()));
    return response;
  } catch (error) {
    if (error instanceof ApiError || signal?.aborted) throw error;
    throw connectionError(error);
  }
}

async function readJson<T>(response: Response, signal?: AbortSignal): Promise<T> {
  try {
    return await response.json() as T;
  } catch (error) {
    if (signal?.aborted) throw error;
    if (error instanceof SyntaxError) {
      throw new ApiError(response.status, { code: 'invalid_json', message: 'Сервер вернул некорректный ответ.' });
    }
    throw connectionError(error);
  }
}

export async function requestJson<T>(path: string, options?: RequestOptions): Promise<T> {
  return readJson<T>(await request(path, options), options?.signal);
}

export async function getOptionalJson<T>(path: string, signal?: AbortSignal): Promise<T | null> {
  const response = await request(path, { signal });
  return response.status === 204 ? null : readJson<T>(response, signal);
}

export function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  return requestJson<T>(path, { signal });
}
