// Ayudantes de las pruebas de la política de una herramienta (historia 2.1, panel).
import { act, fireEvent, screen, within } from '@testing-library/react';
import { json, problem, stubFetch } from './renderApp';

/** Id del servidor simulado. */
export const serverId = '0198c000-0000-7000-8000-000000000001';

const texts = { 1: 'permitir', 2: 'bloquear', 3: 'pedir aprobación' } as const;

/** Herramienta tal como la devuelve el bff. */
export type FakeTool = ReturnType<typeof tool>;

/**
 * Herramienta simulada con su política propuesta o la que se diga.
 * @param name - Nombre; el id es `id-{name}`.
 * @param policy - Política efectiva.
 * @param policySource - Origen de la política.
 * @returns La herramienta.
 */
export function tool(name: string, policy = 3, policySource = 1) {
  return {
    id: `id-${name}`,
    name,
    description: null,
    classification: 3,
    classificationSource: 1,
    policy,
    policySource,
  };
}

/** Una petición en vuelo, que la prueba responde cuando quiere. */
export type Pending = { respond: (response: Response) => void; fail: () => void };
/** Un PUT de política en vuelo. */
export type PendingPut = Pending & { toolId: string; body: unknown };

function deferred() {
  let pending!: Pending;
  const promise = new Promise<Response>((resolve, reject) => {
    pending = { respond: resolve, fail: () => reject(new TypeError('Failed to fetch')) };
  });
  return { promise, ...pending };
}

/**
 * bff simulado de la pantalla Servidor: GET responde al momento (salvo con `holdGets`) con las herramientas
 * guardadas en `state`, y los PUT de política y la relectura quedan en vuelo.
 * @param tools - Herramientas iniciales.
 * @param roles - Roles del usuario de la sesión.
 * @returns El estado, las peticiones en vuelo y las formas de responderlas.
 */
export function stubPolicyBff(tools: FakeTool[], roles = [1]) {
  const state = { tools, holdGets: false, gets: 0 };
  const puts: PendingPut[] = [];
  const refreshes: Pending[] = [];
  const heldGets: Pending[] = [];
  const server = (list = state.tools) => ({
    id: serverId,
    name: 'Gestor de tareas',
    url: 'http://sample-server:8080/mcp',
    hasCredential: true,
    toolsReadAt: '2026-12-30T09:00:00Z',
    tools: list,
  });
  stubFetch(({ method, path, body }) => {
    if (path === '/api/auth/me') return json(200, { username: 'admin', displayName: 'Lucía', roles });
    if (method === 'GET' && path === `/api/servers/${serverId}`) {
      state.gets += 1;
      if (!state.holdGets) return json(200, server());
      const { promise, ...pending } = deferred();
      heldGets.push(pending);
      return promise;
    }
    if (method === 'POST' && path === `/api/servers/${serverId}/refresh`) {
      const { promise, ...pending } = deferred();
      refreshes.push(pending);
      return promise;
    }
    const put = /^\/api\/tools\/([^/]+)\/policy$/.exec(path);
    if (method === 'PUT' && put) {
      const { promise, ...pending } = deferred();
      puts.push({ toolId: decodeURIComponent(put[1]), body, ...pending });
      return promise;
    }
    return problem(404, 19, 'invalid_request');
  });

  /** Guarda lo que pide el PUT y responde 200 con la herramienta, como el bff. */
  async function save(put: PendingPut) {
    const { policy } = put.body as { policy: number };
    const saved = { ...state.tools.find((t) => t.id === put.toolId)!, policy, policySource: 2 };
    state.tools = state.tools.map((t) => (t.id === saved.id ? saved : t));
    put.respond(json(200, saved));
    await flush();
  }

  return { state, puts, refreshes, heldGets, server, save };
}

/** Deja que las respuestas lleguen a la pantalla. */
export async function flush() {
  await act(() => new Promise((resolve) => setTimeout(resolve, 30)));
}

/**
 * El selector «Política de {herramienta}».
 * @param name - Herramienta.
 * @returns El selector.
 */
export function select(name: string) {
  return screen.getByRole('combobox', { name: `Política de ${name}` }) as HTMLSelectElement;
}

/**
 * Texto de la opción elegida del selector de una herramienta.
 * @param name - Herramienta.
 * @returns El texto.
 */
export function chosen(name: string) {
  return select(name).selectedOptions[0].textContent;
}

/**
 * Elige una política en el selector de una herramienta, como el usuario.
 * @param name - Herramienta.
 * @param policy - Número de la política.
 */
export async function choose(name: string, policy: keyof typeof texts) {
  const control = select(name);
  const option = [...control.options].find((o) => o.textContent === texts[policy])!;
  fireEvent.change(control, { target: { value: option.value } });
  await flush();
}

/**
 * Fila de la tabla de una herramienta.
 * @param name - Herramienta.
 * @returns La fila.
 */
export function row(name: string) {
  return screen.getByText(name).closest('tr')!;
}

/**
 * Marca «Propuesta» o «Manual» de una herramienta.
 * @param name - Herramienta.
 * @returns El texto de las marcas de su fila.
 */
export function mark(name: string) {
  return within(row(name))
    .queryAllByText(/^(Propuesta|Manual)$/)
    .map((e) => e.textContent)
    .join();
}

/**
 * Lo que dicen las regiones `role="status"` de la celda de la política de una herramienta.
 * @param name - Herramienta.
 * @returns El texto, o cadena vacía.
 */
export function status(name: string) {
  return within(select(name).closest('td')!)
    .queryAllByRole('status')
    .map((e) => e.textContent)
    .join('')
    .trim();
}

/**
 * Lo que dicen las alertas de la celda de la política de una herramienta.
 * @param name - Herramienta.
 * @returns El texto, o cadena vacía.
 */
export function alert(name: string) {
  return within(select(name).closest('td')!)
    .queryAllByRole('alert')
    .map((e) => e.textContent)
    .join('')
    .trim();
}
