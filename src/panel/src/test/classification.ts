// Ayudantes de las pruebas de la clasificación de una herramienta (historia 2.2, panel).
import { fireEvent, screen, within } from '@testing-library/react';
import { flush, serverId } from './policy';
import { json, problem, renderApp, stubFetch } from './renderApp';

const classifications = { 1: 'solo lectura', 2: 'normal', 3: 'destructiva', 4: 'sin anotar' } as const;
const policies = { 1: 'permitir', 2: 'bloquear', 3: 'pedir aprobación' } as const;

// Política que propone el bff simulado según la clasificación: la regla es del dominio, aquí solo se imita.
const proposed: Record<number, number> = { 1: 1, 2: 1, 3: 3, 4: 3 };

/** Herramienta tal como la devuelve el bff. */
export type FakeTool = ReturnType<typeof tool>;

/**
 * Herramienta simulada; por defecto, sin anotar y con la política propuesta.
 * @param name - Nombre; el id es `id-{name}`.
 * @param overrides - Campos distintos de los de partida.
 * @returns La herramienta.
 */
export function tool(
  name: string,
  overrides: Partial<{ classification: number; classificationSource: number; policy: number; policySource: number }> = {},
) {
  return {
    id: `id-${name}`,
    name,
    description: null,
    classification: 4,
    classificationSource: 1,
    policy: 3,
    policySource: 1,
    ...overrides,
  };
}

/** Una petición en vuelo, que la prueba responde cuando quiere. */
export type Pending = { respond: (response: Response) => void; fail: () => void };
/** Un PUT de política o de clasificación en vuelo. */
export type PendingPut = Pending & { toolId: string; setting: 'policy' | 'classification'; body: unknown };

function deferred() {
  let pending!: Pending;
  const promise = new Promise<Response>((resolve, reject) => {
    pending = { respond: resolve, fail: () => reject(new TypeError('Failed to fetch')) };
  });
  return { promise, ...pending };
}

/**
 * bff simulado de la pantalla Servidor con los dos ajustes: GET responde al momento (salvo con `holdGets`) con las
 * herramientas de `state`, y los PUT y la relectura quedan en vuelo.
 * @param tools - Herramientas iniciales.
 * @returns El estado, las peticiones en vuelo y las formas de responderlas.
 */
export function stubSettingsBff(tools: FakeTool[]) {
  const state = { tools, holdGets: false, gets: 0 };
  const puts: PendingPut[] = [];
  const refreshes: Pending[] = [];
  const heldGets: Pending[] = [];
  const server = () => ({
    id: serverId,
    name: 'Gestor de tareas',
    url: 'http://sample-server:8080/mcp',
    hasCredential: true,
    toolsReadAt: '2026-12-30T09:00:00Z',
    tools: state.tools,
  });
  stubFetch(({ method, path, body }) => {
    if (path === '/api/auth/me') return json(200, { username: 'admin', displayName: 'Lucía', roles: [1] });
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
    const put = /^\/api\/tools\/([^/]+)\/(policy|classification)$/.exec(path);
    if (method === 'PUT' && put) {
      const { promise, ...pending } = deferred();
      puts.push({
        toolId: decodeURIComponent(put[1]),
        setting: put[2] as PendingPut['setting'],
        body,
        ...pending,
      });
      return promise;
    }
    return problem(404, 19, 'invalid_request');
  });

  /** Guarda lo que pide el PUT y responde 200 con la herramienta, como el bff. */
  async function save(put: PendingPut) {
    const current = state.tools.find((t) => t.id === put.toolId)!;
    let saved: FakeTool;
    if (put.setting === 'policy') {
      saved = { ...current, policy: (put.body as { policy: number }).policy, policySource: 2 };
    } else {
      const { classification } = put.body as { classification: number };
      saved = {
        ...current,
        classification,
        classificationSource: 2,
        policy: current.policySource === 2 ? current.policy : proposed[classification],
      };
    }
    state.tools = state.tools.map((t) => (t.id === saved.id ? saved : t));
    put.respond(json(200, saved));
    await flush();
  }

  return { state, puts, refreshes, heldGets, server, save };
}

/**
 * Abre la pantalla Servidor con el bff simulado.
 * @param tools - Herramientas iniciales.
 * @returns El bff simulado y lo que devuelve `renderApp`.
 */
export async function openServer(tools: FakeTool[]) {
  const bff = stubSettingsBff(tools);
  const view = renderApp(`/servers/${serverId}`);
  await screen.findByText(tools[0].name);
  return { bff, ...view };
}

const selector = (label: string) => screen.getByRole('combobox', { name: label }) as HTMLSelectElement;
const texts = (container: HTMLElement, role: string) =>
  within(container)
    .queryAllByRole(role)
    .map((e) => e.textContent)
    .join('')
    .trim();

function cellOf(label: (name: string) => string, options: Record<number, string>) {
  const control = (name: string) => selector(label(name));
  const cell = (name: string) => control(name).closest('td')!;
  return {
    control,
    cell,
    chosen: (name: string) => control(name).selectedOptions[0].textContent,
    /** Elige una opción, como el usuario, y deja que la pantalla responda. */
    choose: async (name: string, value: number) => {
      const option = [...control(name).options].find((o) => o.textContent === options[value])!;
      fireEvent.change(control(name), { target: { value: option.value } });
      await flush();
    },
    status: (name: string) => texts(cell(name), 'status'),
    alert: (name: string) => texts(cell(name), 'alert'),
    /** Marca «Propuesta» o «Manual» de la celda, o cadena vacía. */
    mark: (name: string) =>
      within(cell(name))
        .queryAllByText(/^(Propuesta|Manual)$/)
        .map((e) => e.textContent)
        .join(),
  };
}

/** La celda «Clasificación de {herramienta}». */
export const classification = cellOf((name) => `Clasificación de ${name}`, classifications);
/** La celda «Política de {herramienta}». */
export const policy = cellOf((name) => `Política de ${name}`, policies);
