// Cliente fetch del bff: mismo origen, con la cookie de sesión (AD-14).
import type { Role } from '../domain/enums';

/** Usuario de la sesión, tal como lo devuelve el bff. */
export type Me = { username: string; displayName: string; roles: Role[] };

/** Error de la API: `code` solo viene si la respuesta es un ProblemDetails de Holdpoint. */
export class ApiError extends Error {
  /** Código de estado HTTP de la respuesta. */
  readonly status: number;
  /** Código de error estable de Holdpoint (`ErrorCode`), si la respuesta lo traía. */
  readonly code?: number;

  /**
   * Crea el error de una respuesta no satisfactoria.
   * @param status - Código de estado HTTP.
   * @param code - Código de error de Holdpoint, si lo hay.
   */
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

/** Llamadas a la API del bff (mismo origen, con la cookie de sesión). */
export const api = {
  /** Lee el usuario de la sesión actual (GET /api/auth/me). */
  me: () => request<Me>('/api/auth/me'),
  /** Entra con usuario y contraseña (POST /api/auth/login) y deja la cookie de sesión. */
  login: (username: string, password: string) =>
    request<Me>('/api/auth/login', { method: 'POST', body: JSON.stringify({ username, password }) }),
  /** Cierra la sesión (POST /api/auth/logout). */
  logout: () => request<void>('/api/auth/logout', { method: 'POST' }),
};
