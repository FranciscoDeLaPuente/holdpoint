// Cliente fetch del bff: mismo origen, con la cookie de sesión (AD-14).
import type { Classification, ClassificationSource, Policy, PolicySource, Role } from '../domain/enums';

/** Usuario de la sesión, tal como lo devuelve el bff. */
export type Me = { username: string; displayName: string; roles: Role[] };

/** Servidor registrado, tal como lo devuelve el bff en la lista (sin la credencial). */
export type ServerSummary = {
  id: string;
  name: string;
  url: string;
  /** Número de herramientas activas. */
  toolCount: number;
  /** Última lectura de sus herramientas (ISO 8601). */
  toolsReadAt: string;
};

/** Herramienta activa de un servidor, con su clasificación y su política efectivas. */
export type Tool = {
  id: string;
  /** Nombre exacto en MCP. */
  name: string;
  /** Descripción que declara el servidor, si la hay. */
  description: string | null;
  classification: Classification;
  classificationSource: ClassificationSource;
  policy: Policy;
  policySource: PolicySource;
};

/** Servidor registrado con sus herramientas activas, tal como lo devuelve el bff (sin la credencial). */
export type Server = {
  id: string;
  name: string;
  url: string;
  hasCredential: boolean;
  /** Última lectura de sus herramientas (ISO 8601). */
  toolsReadAt: string;
  tools: Tool[];
};

/** Resultado de volver a leer las herramientas: nombres de lo que cambió y el servidor como queda. */
export type RefreshResult = {
  /** Nuevas y reaparecidas. */
  added: string[];
  /** Las que el servidor ya no ofrece. */
  retired: string[];
  /** Las que cambian de clasificación. */
  changed: string[];
  server: Server;
};

/** Datos del alta de un servidor; `credential` es `null` si no pide ninguna. */
export type RegisterServerRequest = { name: string; url: string; credential: string | null };

/** Error de la API: `code` solo viene si la respuesta es un ProblemDetails de Holdpoint. */
export class ApiError extends Error {
  /** Código de estado HTTP de la respuesta. */
  readonly status: number;
  /** Código de error estable de Holdpoint (`ErrorCode`), si la respuesta lo traía. */
  readonly code?: number;
  /** Motivo del fallo de conexión (`ConnectionFailureReason`), si la respuesta lo traía. */
  readonly reason?: number;

  /**
   * Crea el error de una respuesta no satisfactoria.
   * @param status - Código de estado HTTP.
   * @param code - Código de error de Holdpoint, si lo hay.
   * @param reason - Motivo del fallo de conexión, si lo hay.
   */
  constructor(status: number, code?: number, reason?: number) {
    super(`HTTP ${status}${code === undefined ? '' : ` (code ${code})`}`);
    this.status = status;
    this.code = code;
    this.reason = reason;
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
    let reason: number | undefined;
    try {
      const body = (await response.json()) as { code?: unknown; reason?: unknown };
      if (typeof body.code === 'number') code = body.code;
      if (typeof body.reason === 'number') reason = body.reason;
    } catch {
      // Sin cuerpo JSON (por ejemplo un 502 del proxy): queda sin `code`.
    }
    throw new ApiError(response.status, code, reason);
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
  /** Lee los servidores registrados (GET /api/servers). Falla si la respuesta no es una lista. */
  servers: async () => {
    const list = await request<ServerSummary[]>('/api/servers');
    if (!Array.isArray(list)) throw new Error('The server list response is not an array.');
    return list;
  },
  /** Lee un servidor con sus herramientas (GET /api/servers/{id}). Falla si la respuesta no trae la lista `tools`. */
  server: async (id: string) => {
    const server = await request<Server>(`/api/servers/${encodeURIComponent(id)}`);
    if (!Array.isArray(server?.tools)) throw new Error('The server response has no tool list.');
    return server;
  },
  /** Vuelve a leer las herramientas (POST /api/servers/{id}/refresh). Falla si la respuesta no trae las listas. */
  refreshServer: async (id: string) => {
    const result = await request<RefreshResult>(`/api/servers/${encodeURIComponent(id)}/refresh`, { method: 'POST' });
    const lists = [result?.added, result?.retired, result?.changed, result?.server?.tools];
    if (!lists.every(Array.isArray)) throw new Error('The refresh response has missing lists.');
    return result;
  },
  /** Pone la política de una herramienta (PUT /api/tools/{id}/policy). Falla si la respuesta no trae la herramienta. */
  setToolPolicy: async (id: string, policy: Policy) => {
    const tool = await request<Tool>(`/api/tools/${encodeURIComponent(id)}/policy`, {
      method: 'PUT',
      body: JSON.stringify({ policy }),
    });
    if (typeof tool?.policy !== 'number') throw new Error('The policy response is not a tool.');
    return tool;
  },
  /**
   * Corrige la clasificación de una herramienta (PUT /api/tools/{id}/classification). Falla si la respuesta no trae
   * la herramienta.
   */
  setToolClassification: async (id: string, classification: Classification) => {
    const tool = await request<Tool>(`/api/tools/${encodeURIComponent(id)}/classification`, {
      method: 'PUT',
      body: JSON.stringify({ classification }),
    });
    if (typeof tool?.classification !== 'number' || typeof tool.policy !== 'number') {
      throw new Error('The classification response is not a tool.');
    }
    return tool;
  },
  /** Registra un servidor (POST /api/servers); `signal` permite interrumpir el intento. */
  registerServer: (body: RegisterServerRequest, signal?: AbortSignal) =>
    request<{ id: string }>('/api/servers', { method: 'POST', body: JSON.stringify(body), signal }),
};
