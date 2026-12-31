// Pruebas pedidas por la revisión de la spec 1.1.3.
import { onlineManager, QueryClientProvider } from '@tanstack/react-query';
import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { afterEach, expect, test, vi } from 'vitest';
import { createQueryClient } from './api/queryClient';
import { routes } from './routes';
import { renderApp } from './test/renderApp';
import { created, failure, fields, fill, newId, openDialog, stubBff, submitButton, valid } from './test/servers';

const emptyText = 'Todavía no hay servidores. Registra el primero.';
const generic = 'No se pudo completar. Inténtalo de nuevo.';

afterEach(() => {
  onlineManager.setOnline(true);
  vi.restoreAllMocks();
});

// Como renderApp, pero con el cliente de consultas a la vista para inspeccionar sus cachés.
function renderWithClient(path: string) {
  const router = createMemoryRouter(routes, { initialEntries: [path] });
  const queryClient = createQueryClient(() => void router.navigate('/login'));
  render(
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  );
  return { router, queryClient };
}

// Busca un texto en cualquier propiedad, a cualquier profundidad.
function holds(value: unknown, secret: string, seen = new Set<object>()): boolean {
  if (typeof value === 'string') return value.includes(secret);
  if (value === null || typeof value !== 'object' || seen.has(value)) return false;
  seen.add(value);
  return Object.getOwnPropertyNames(value).some((name) =>
    holds((value as Record<string, unknown>)[name], secret, seen),
  );
}

// Lo que guardan las dos cachés: claves y estado de las consultas, y variables y estado de las mutaciones.
function cached(queryClient: ReturnType<typeof createQueryClient>) {
  return [
    ...queryClient.getQueryCache().getAll().map((query) => [query.queryKey, query.state]),
    ...queryClient.getMutationCache().getAll().map((mutation) => [mutation.state, mutation.options.mutationKey]),
  ];
}

// Envía el alta desde /servers/new con una respuesta de error.
async function submitFailing(status: number, code: number) {
  stubBff({ register: () => failure(status, code) });
  renderApp('/servers/new');
  const inputs = await fill();
  await userEvent.click(submitButton());
  return inputs;
}

test('Revision_la_credencial_va_en_un_campo_de_contrasena', async () => {
  stubBff();
  renderApp('/servers/new');
  expect((await fields()).credential.type).toBe('password');
});

test('Revision_la_credencial_no_queda_en_las_caches_de_consultas_ni_mutaciones', async () => {
  const user = userEvent.setup();
  stubBff({ register: () => failure(422, 22) });
  const { router, queryClient } = renderWithClient('/servers/new');
  await fill();
  await user.click(submitButton());
  await screen.findByRole('alert');

  expect(queryClient.getMutationCache().getAll(), 'el alta pasa por una mutación').toHaveLength(1);
  expect(holds(cached(queryClient), valid.credential), 'tras el fallo').toBe(false);

  await user.click(screen.getByRole('button', { name: 'Cancelar' }));
  await waitFor(() => expect(router.state.location.pathname).toBe('/servers'));
  await waitFor(() => expect(queryClient.getMutationCache().getAll()).toHaveLength(0));
  expect(holds(cached(queryClient), valid.credential), 'tras salir').toBe(false);
});

test('Revision_con_el_nombre_repetido_el_foco_va_al_nombre', async () => {
  const { name } = await submitFailing(409, 4);
  await waitFor(() => expect(document.activeElement).toBe(name));
});

test('Revision_con_otro_fallo_el_foco_va_a_la_credencial', async () => {
  const { credential } = await submitFailing(503, 20);
  await screen.findByRole('alert');
  await waitFor(() => expect(document.activeElement).toBe(credential));
});

test('Revision_con_el_error_llegado_con_el_dialogo_abierto_el_foco_va_a_la_credencial', async () => {
  // Como en el navegador, al cerrarse el diálogo el foco vuelve a donde estaba antes de abrirlo.
  const { showModal, close } = HTMLDialogElement.prototype;
  let previous: Element | null = null;
  vi.spyOn(HTMLDialogElement.prototype, 'showModal').mockImplementation(function (this: HTMLDialogElement) {
    previous = document.activeElement;
    showModal.call(this);
  });
  vi.spyOn(HTMLDialogElement.prototype, 'close').mockImplementation(function (this: HTMLDialogElement) {
    if (!this.open) return;
    close.call(this);
    (previous as HTMLElement | null)?.focus();
  });
  const user = userEvent.setup();
  const bff = stubBff();
  renderApp('/servers/new');
  const { credential } = await fill();
  await user.click(submitButton());
  await user.click(screen.getByRole('button', { name: 'Cancelar' }));
  await screen.findByRole('dialog', { name: '¿Salir del alta?' });

  bff.pending[0].respond(failure(503, 20));

  await screen.findByRole('alert');
  await waitFor(() => expect(openDialog()).toBeNull());
  await waitFor(() => expect(document.activeElement).toBe(credential));
});

test('Revision_atras_tras_el_201_vuelve_a_la_pantalla_anterior_al_formulario', async () => {
  stubBff({ register: created });
  const { router } = renderApp('/servers');
  await screen.findByRole('heading', { level: 1, name: 'Servidores' });
  await act(() => router.navigate('/servers/new'));
  await fill();
  await userEvent.click(submitButton());
  await waitFor(() => expect(router.state.location.pathname).toBe(`/servers/${newId}`));

  await act(() => router.navigate(-1));

  await waitFor(() => expect(router.state.location.pathname).toBe('/servers'));
});

// Entra en Ajustes con red (para tener la sesión), la corta y hace que fetch falle.
async function goOffline(path: string) {
  const bff = stubBff();
  const view = renderApp('/settings');
  await screen.findByRole('heading', { level: 1, name: 'Ajustes' });
  bff.mock.mockImplementation(() => Promise.reject(new TypeError('Failed to fetch')));
  onlineManager.setOnline(false);
  await act(() => view.router.navigate(path));
}

test('Revision_sin_red_la_lista_muestra_el_error_con_reintentar', async () => {
  await goOffline('/servers');
  // Los fallos de red se reintentan solos (1 s y 2 s) antes de dar el error.
  expect(await screen.findByText(generic, {}, { timeout: 6000 })).toBeTruthy();
  expect(screen.getByRole('button', { name: 'Reintentar' })).toBeTruthy();
}, 15000);

test('Revision_sin_red_el_alta_muestra_el_texto_generico', async () => {
  const user: UserEvent = userEvent.setup();
  await goOffline('/servers/new');
  await fill();
  await user.click(submitButton());
  expect((await screen.findByRole('alert')).textContent).toContain(generic);
});

test('Revision_el_alta_y_el_servidor_tienen_un_unico_h1_y_su_titulo_de_pestana', async () => {
  const cases = [
    { path: '/servers/new', h1: 'Servidores', name: 'Alta de servidor' },
    { path: `/servers/${newId}`, h1: 'Servidor', name: 'Servidor' },
  ];
  for (const { path, h1, name } of cases) {
    stubBff();
    const view = renderApp(path);
    await screen.findByRole('heading', { level: 1, name: h1 });
    expect(screen.getAllByRole('heading', { level: 1 }), path).toHaveLength(1);
    await waitFor(() => expect(document.title, path).toBe(`${name} · Holdpoint`));
    view.unmount();
    document.title = '';
  }
});

test('Revision_tras_registrar_no_se_muestra_la_lista_vacia_en_cache_mientras_se_vuelve_a_pedir', async () => {
  const user = userEvent.setup();
  let registered = false;
  const bff = stubBff({
    list: () =>
      registered ? new Promise<Response>(() => {}) : new Response('[]', { headers: { 'Content-Type': 'application/json' } }),
    register: () => {
      registered = true;
      return created();
    },
  });
  const { router } = renderApp('/servers');
  await screen.findByText(emptyText);
  await user.click(screen.getByRole('button', { name: 'Registrar servidor' }));
  await fill();
  await user.click(submitButton());
  await waitFor(() => expect(router.state.location.pathname).toBe(`/servers/${newId}`));

  await act(() => router.navigate('/servers'));
  await waitFor(() => expect(bff.calls('GET', '/api/servers')).toHaveLength(2));

  expect(screen.queryByText(emptyText)).toBeNull();
  expect(screen.getByRole('status', { name: 'Cargando' })).toBeTruthy();
});
