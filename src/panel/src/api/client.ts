// Cliente fetch del bff: mismo origen, con la cookie de sesión (AD-14).
import type { Role } from '../domain/enums';

export type Me = { username: string; displayName: string; roles: Role[] };

// Error de la API: `code` solo viene si la respuesta es un ProblemDetails de Holdpoint.
export class ApiError extends Error {
  readonly status: number;
  readonly code?: number;

  constructor(status: number, code?: number) {
    super(`HTTP ${status}${code === undefined ? '' : ` (code ${code})`}`);
    this.status = status;
    this.code = code;
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(path, {
    ...init,
    credentials: 'same-origin',
    headers: { Accept: 'application/json', ...(init.body ? { 'Content-Type': 'application/json' } : {}) },
  });
  if (!response.ok) {
    let code: number | undefined;
    try {
      const body = (await response.json()) as { code?: unknown };
      if (typeof body.code === 'number') code = body.code;
    } catch {
      // Sin cuerpo JSON (por ejemplo un 502 del proxy): queda sin `code`.
    }
    throw new ApiError(response.status, code);
  }
  // Sin cuerpo (204, como el logout): no hay nada que leer.
  if (response.status === 204 || response.headers.get('Content-Length') === '0') return undefined as T;
  return (await response.json()) as T;
}

export const api = {
  me: () => request<Me>('/api/auth/me'),
  login: (username: string, password: string) =>
    request<Me>('/api/auth/login', { method: 'POST', body: JSON.stringify({ username, password }) }),
  logout: () => request<void>('/api/auth/logout', { method: 'POST' }),
};
