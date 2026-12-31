// Issue #94, pruebas de la revisión: D-11, D-12 y dos huecos de D-4 y D-1.
import { StrictMode } from 'react';
import { QueryClientProvider } from '@tanstack/react-query';
import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { afterEach, expect, test, vi } from 'vitest';
import { createQueryClient } from './api/queryClient';
import { routes } from './routes';
import { json, renderApp } from './test/renderApp';
import { created, dialogTitle, failure, fill, newId, stubBff, submitButton, type FakeBff } from './test/servers';

const signUp = 'Alta de servidor';
const emptyText = 'Todavía no hay servidores. Registra el primero.';
const server = (id: string, name: string) => ({
  id,
  name,
  url: `https://${name}.ejemplo.local/mcp`,
  toolCount: 3,
  toolsReadAt: '2026-11-27T09:42:00Z',
});
const old = server('0198c000-0000-7000-8000-00000000000a', 'gestor-tareas');
const added = server(newId, 'notas');

afterEach(() => {
  vi.restoreAllMocks();
});

const openTitles = () => [...document.querySelectorAll('dialog[open]')].map(dialogTitle);
const settle = () => act(() => new Promise<void>((resolve) => setTimeout(resolve, 20)));
const registerButton = () => screen.getByRole('button', { name: 'Registrar servidor' });

// Una lista que responde cuando la prueba quiere; antes, si se da, responde `first` a la primera petición.
function deferredList(first?: unknown[]) {
  const pending: ((response: Response) => void)[] = [];
  let answerFirst = first !== undefined;
  const list = () => {
    if (answerFirst) {
      answerFirst = false;
      return json(200, first);
    }
    return new Promise<Response>((resolve) => pending.push(resolve));
  };
  const respond = (servers: unknown[]) => act(async () => pending.splice(0).forEach((resolve) => resolve(json(200, servers))));
  return { list, respond };
}

// Abre la lista con un servidor y, desde su botón, el alta. Las peticiones siguientes de la lista quedan en espera.
async function openFromList(user: UserEvent, options: Pick<FakeBff, 'register'> = {}) {
  const { list, respond } = deferredList([old]);
  const bff = stubBff({ list, ...options });
  const { router } = renderApp('/servers');
  await screen.findByRole('link', { name: old.name });
  await user.click(registerButton());
  await screen.findByRole('dialog', { name: signUp });
  const gets = () => bff.calls('GET', '/api/servers').length;
  return { router, bff, respond, gets };
}

// Tras cerrar: se vuelve a pedir la lista, la anterior sigue a la vista mientras tanto y luego llega la fila nueva.
async function expectReloaded({ respond, gets }: Awaited<ReturnType<typeof openFromList>>, before: number) {
  await waitFor(() => expect(gets()).toBeGreaterThan(before));
  expect(screen.getByRole('link', { name: old.name })).toBeTruthy();
  expect(screen.queryByRole('status', { name: 'Cargando' })).toBeNull();

  await respond([old, added]);

  expect(await screen.findByRole('link', { name: added.name })).toBeTruthy();
}

test('D11_tras_un_409_al_cancelar_la_lista_se_vuelve_a_pedir_sin_dejar_de_verse', async () => {
  const user = userEvent.setup();
  const view = await openFromList(user, { register: () => failure(409, 4) });
  await fill({ name: added.name });
  await user.click(submitButton());
  await screen.findByText('Ya hay un servidor con ese nombre.');
  const before = view.gets();

  await user.click(screen.getByRole('button', { name: 'Cancelar' }));

  await expectReloaded(view, before);
});

test('D11_al_interrumpir_mientras_conecta_la_lista_se_vuelve_a_pedir', async () => {
  const user = userEvent.setup();
  const view = await openFromList(user);
  await fill();
  await user.click(submitButton());
  await screen.findByRole('button', { name: 'Conectando…' });
  await user.click(screen.getByRole('button', { name: 'Cancelar' }));
  const before = view.gets();

  await user.click(await screen.findByRole('button', { name: 'Interrumpir y salir' }));

  await waitFor(() => expect(view.router.state.location.pathname).toBe('/servers'));
  await expectReloaded(view, before);
});

test('D11_al_cerrar_con_atras_la_lista_se_vuelve_a_pedir', async () => {
  const user = userEvent.setup();
  const view = await openFromList(user);
  const before = view.gets();

  await act(() => view.router.navigate(-1));

  await waitFor(() => expect(openTitles()).toEqual([]));
  await expectReloaded(view, before);
});

// Enlace directo con la lista sin responder, cerrado con Esc: el foco está en «Registrar servidor».
async function closeDirectLinkWhileLoading(user: UserEvent) {
  const { list, respond } = deferredList();
  stubBff({ list });
  const { router } = renderApp('/servers/new');
  await screen.findByRole('dialog', { name: signUp });
  await user.keyboard('{Escape}');
  await waitFor(() => expect(router.state.location.pathname).toBe('/servers'));
  await waitFor(() => expect(document.activeElement).toBe(registerButton()));
  return respond;
}

test('D12_si_la_lista_llega_vacia_tras_cerrar_el_foco_sigue_en_registrar_servidor', async () => {
  const respond = await closeDirectLinkWhileLoading(userEvent.setup());

  await respond([]);

  await screen.findByText(emptyText);
  await waitFor(() => expect(document.activeElement).toBe(registerButton()));
});

test('D12_si_el_foco_ya_esta_en_otro_control_la_lista_vacia_no_lo_mueve', async () => {
  const respond = await closeDirectLinkWhileLoading(userEvent.setup());
  const other = screen.getByRole('button', { name: 'Salir' });
  act(() => other.focus());

  await respond([]);

  await screen.findByText(emptyText);
  await settle();
  expect(document.activeElement).toBe(other);
});

test('D4_tras_cancelar_atras_no_vuelve_a_abrir_el_alta', async () => {
  const user = userEvent.setup();
  stubBff({ list: () => json(200, [old]) });
  const { router } = renderApp('/settings');
  await screen.findByRole('heading', { level: 1, name: 'Ajustes' });
  await act(() => router.navigate('/servers'));
  await user.click(await screen.findByRole('button', { name: 'Registrar servidor' }));
  await screen.findByRole('dialog', { name: signUp });
  await user.click(screen.getByRole('button', { name: 'Cancelar' }));
  await waitFor(() => expect(openTitles()).toEqual([]));

  await act(() => router.navigate(-1));
  await settle();

  expect(router.state.location.pathname).not.toBe('/servers/new');
  expect(openTitles()).toEqual([]);
});

// En el navegador, `close` se emite en una tarea posterior; la imitación de test/setup.ts lo emite al momento.
// Sin esto, el cierre y la reapertura de StrictMode no se comportan como en desarrollo.
function emitCloseLater() {
  const close = HTMLDialogElement.prototype.close;
  vi.spyOn(HTMLDialogElement.prototype, 'close').mockImplementation(function (this: HTMLDialogElement) {
    const dispatch = this.dispatchEvent;
    this.dispatchEvent = (event: Event) => {
      if (event.type !== 'close') return dispatch.call(this, event);
      setTimeout(() => dispatch.call(this, event));
      return true;
    };
    close.call(this);
    this.dispatchEvent = dispatch;
  });
}

test('D1_con_StrictMode_el_alta_se_abre_y_registra_sin_cierres_ni_confirmacion', async () => {
  emitCloseLater();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  const user = userEvent.setup();
  const bff = stubBff({ list: () => json(200, [old]), register: created });
  const router = createMemoryRouter(routes, { initialEntries: ['/servers/new'] });
  render(
    <StrictMode>
      <QueryClientProvider client={createQueryClient(() => void router.navigate('/login'))}>
        <RouterProvider router={router} />
      </QueryClientProvider>
    </StrictMode>,
  );
  await screen.findByRole('dialog', { name: signUp });
  await settle();

  expect(router.state.location.pathname).toBe('/servers/new');
  expect(openTitles()).toEqual([signUp]);

  await fill();
  await user.click(submitButton());

  await waitFor(() => expect(router.state.location.pathname).toBe(`/servers/${newId}`));
  await settle();
  expect(router.state.location.pathname).toBe(`/servers/${newId}`);
  expect(openTitles()).toEqual([]);
  expect(showModal.mock.contexts.map((dialog) => dialogTitle(dialog as Element))).not.toContain('¿Salir del alta?');
  expect(bff.calls('POST', '/api/servers')).toHaveLength(1);
});
