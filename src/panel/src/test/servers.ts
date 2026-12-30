// Ayudantes de las pruebas de Servidores y del alta (historia 1.1, panel).
import { fireEvent, screen } from '@testing-library/react';
import { vi } from 'vitest';
import { json, stubFetch } from './renderApp';

/** Id que devuelve el alta simulada. */
export const newId = '0198c000-0000-7000-8000-000000000001';

/** Datos válidos del formulario de alta. */
export const valid = { name: 'gestor-tareas', url: 'https://tareas.ejemplo.local/mcp', credential: 'secreto-de-prueba' };

/** Respuesta 201 simulada del alta. */
export const created = () => json(201, { id: newId });

/**
 * Respuesta `ProblemDetails` simulada, con `code` y, si se da, `reason`.
 * @param status - Código de estado HTTP.
 * @param code - Código de error de Holdpoint.
 * @param reason - Motivo del fallo de conexión.
 * @returns La respuesta.
 */
export function failure(status: number, code: number, reason?: number): Response {
  return new Response(JSON.stringify({ type: 'about:blank', title: 'error', status, code, reason }), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  });
}

/** Lo que responde el bff simulado a cada ruta. */
export type FakeBff = {
  /** Roles del usuario de la sesión. */
  roles?: number[];
  /** Respuesta a GET /api/servers. */
  list?: () => Response | Promise<Response>;
  /** Respuesta a POST /api/servers. */
  register?: () => Response | Promise<Response>;
};

/** Una petición de alta en vuelo: cómo responderla y la señal con la que se envió. */
export type PendingRegister = {
  respond: (response: Response) => void;
  signal: AbortSignal | null | undefined;
};

/**
 * Sustituye fetch por un bff simulado. Sin `register`, el alta queda en vuelo (ver `pending`) y,
 * como el fetch real, falla con `AbortError` si se corta su señal.
 * @param options - Respuestas de cada ruta.
 * @returns El simulacro de fetch, las altas en vuelo y las peticiones hechas a una ruta.
 */
export function stubBff({ roles = [1], list = () => json(200, []), register }: FakeBff = {}) {
  const base = stubFetch(({ method, path }) => {
    if (path === '/api/auth/me') return json(200, { username: 'admin', displayName: 'Lucía', roles });
    if (path === '/api/auth/logout') return new Response(null, { status: 204 });
    if (path === '/api/servers' && method === 'GET') return list();
    if (path === '/api/servers' && method === 'POST' && register) return register();
    return failure(404, 19);
  });
  const pending: PendingRegister[] = [];
  const mock = vi.fn((input: RequestInfo | URL, init?: RequestInit) => {
    const isRegister = String(input).endsWith('/api/servers') && init?.method?.toUpperCase() === 'POST';
    if (!isRegister || register) return base(input, init);
    return new Promise<Response>((resolve, reject) => {
      pending.push({ respond: resolve, signal: init?.signal });
      init?.signal?.addEventListener('abort', () => reject(new DOMException('Aborted', 'AbortError')));
    });
  });
  vi.stubGlobal('fetch', mock);
  const calls = (method: string, path: string) =>
    mock.mock.calls.filter(
      ([input, init]) => String(input).endsWith(path) && (init?.method ?? 'GET').toUpperCase() === method,
    );
  return { mock, pending, calls };
}

/**
 * Espera al formulario de alta y devuelve sus campos.
 * @returns Los campos Nombre, URL y Credencial.
 */
export async function fields() {
  return {
    name: (await screen.findByLabelText('Nombre')) as HTMLInputElement,
    url: screen.getByLabelText('URL') as HTMLInputElement,
    credential: screen.getByLabelText('Credencial') as HTMLInputElement,
  };
}

/**
 * Rellena los tres campos del alta.
 * @param values - Valores que sustituyen a los válidos.
 * @returns Los campos.
 */
export async function fill(values: Partial<typeof valid> = {}) {
  const inputs = await fields();
  const all = { ...valid, ...values };
  for (const field of ['name', 'url', 'credential'] as const) {
    fireEvent.change(inputs[field], { target: { value: all[field] } });
  }
  return inputs;
}

/**
 * El botón «Registrar» del formulario.
 * @returns El botón.
 */
export function submitButton() {
  return screen.getByRole('button', { name: 'Registrar' }) as HTMLButtonElement;
}

/**
 * Título propio de un diálogo: el texto al que apunta su `aria-labelledby` (no el de los diálogos que contenga).
 * @param dialog - El `<dialog>`, esté o no en el documento.
 * @returns El título, o cadena vacía.
 */
export function dialogTitle(dialog: Element): string {
  return dialog.querySelector(`[id="${dialog.getAttribute('aria-labelledby')}"]`)?.textContent ?? '';
}

/**
 * El diálogo «¿Salir del alta?», si está abierto encima del alta.
 * @returns El `<dialog>` abierto, o `null`.
 */
export function openDialog() {
  const open = [...document.querySelectorAll<HTMLDialogElement>('dialog[open]')];
  return open.find((dialog) => dialogTitle(dialog) === '¿Salir del alta?') ?? null;
}

/**
 * Descripción accesible de un control: el texto de los elementos de su `aria-describedby`.
 * @param element - Control.
 * @returns El texto, o cadena vacía.
 */
export function describedText(element: Element): string {
  return (element.getAttribute('aria-describedby') ?? '')
    .split(/\s+/)
    .filter(Boolean)
    .map((id) => element.ownerDocument.getElementById(id)?.textContent ?? '')
    .join(' ')
    .trim();
}
