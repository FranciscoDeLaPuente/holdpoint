// El alta de servidor es un diálogo sobre la lista (Issue #94, D-1 a D-10).
import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { expect, test, vi } from 'vitest';
import { json, renderApp } from './test/renderApp';
import {
  created,
  dialogTitle,
  failure,
  fields,
  fill,
  newId,
  openDialog,
  stubBff,
  submitButton,
  type FakeBff,
} from './test/servers';

const signUp = 'Alta de servidor';
const leave = '¿Salir del alta?';
const server = {
  id: newId,
  name: 'gestor-tareas',
  url: 'https://tareas.ejemplo.local/mcp',
  toolCount: 5,
  toolsReadAt: '2026-11-27T09:42:00Z',
};
const withServers = () => json(200, [server]);

// Los títulos de los diálogos abiertos.
const openTitles = () => [...document.querySelectorAll('dialog[open]')].map(dialogTitle);
const settle = () => act(() => new Promise<void>((resolve) => setTimeout(resolve, 20)));
const registerButton = () => screen.getByRole('button', { name: 'Registrar servidor' });

// El diálogo del alta, ya abierto.
const signUpDialog = () => screen.findByRole<HTMLDialogElement>('dialog', { name: signUp });

// Abre la lista y, desde su botón, el alta.
async function openFromList(user: UserEvent, options: FakeBff = { list: withServers }) {
  const bff = stubBff(options);
  const view = renderApp('/servers');
  await screen.findByRole(options.list === withServers ? 'link' : 'button', {
    name: options.list === withServers ? server.name : 'Registrar servidor',
  });
  await user.click(registerButton());
  const dialog = await signUpDialog();
  return { ...view, bff, dialog };
}

// Abre el alta, la rellena y la envía; la respuesta queda pendiente.
async function startRegister(user: UserEvent) {
  const opened = await openFromList(user);
  await fill();
  await user.click(submitButton());
  await screen.findByRole('button', { name: 'Conectando…' });
  return { ...opened, request: opened.bff.pending[0] };
}

type View = Awaited<ReturnType<typeof openFromList>>;
const ways: { way: string; close: (user: UserEvent, view: Pick<View, 'router'>) => Promise<unknown> }[] = [
  { way: 'con Cancelar', close: (user) => user.click(screen.getByRole('button', { name: 'Cancelar' })) },
  { way: 'con Esc', close: (user) => user.keyboard('{Escape}') },
  { way: 'con Atrás', close: (_user, { router }) => act(() => router.navigate(-1)) },
];

test('D1_el_alta_es_un_dialogo_modal_sobre_la_lista_con_su_titulo_de_pestana', async () => {
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  stubBff({ list: withServers });
  renderApp('/servers/new');

  const dialog = await signUpDialog();

  expect(showModal.mock.contexts).toContain(dialog);
  expect(screen.getAllByRole('heading', { level: 1 }).map((h1) => h1.textContent)).toEqual(['Servidores']);
  expect(await screen.findByRole('link', { name: server.name })).toBeTruthy();
  expect(dialog.contains(screen.getByRole('table'))).toBe(false);
  for (const label of ['Nombre', 'URL', 'Credencial']) expect(within(dialog).getByLabelText(label)).toBeTruthy();
  await waitFor(() => expect(document.title).toBe('Alta de servidor · Holdpoint'));

  await userEvent.click(within(dialog).getByRole('button', { name: 'Cancelar' }));
  await waitFor(() => expect(document.title).toBe('Servidores · Holdpoint'));
});

test.each([
  { from: 'la cabecera', list: withServers },
  { from: 'el estado vacio', list: () => json(200, []) },
])('D2_registrar_servidor_abre_el_dialogo ($from)', async ({ list }) => {
  const user = userEvent.setup();
  stubBff({ list });
  const { router } = renderApp('/servers');
  await screen.findByText(list === withServers ? server.name : 'Todavía no hay servidores. Registra el primero.');

  await user.click(registerButton());

  expect(await signUpDialog()).toBeTruthy();
  expect(router.state.location.pathname).toBe('/servers/new');
});

test('D2_un_enlace_directo_abre_el_dialogo', async () => {
  stubBff({ list: withServers });
  renderApp('/servers/new');
  expect(await signUpDialog()).toBeTruthy();
});

test.each(ways)('D3_el_foco_va_a_nombre_y_al_cerrar_a_registrar_servidor ($way)', async ({ close }) => {
  const user = userEvent.setup();
  const view = await openFromList(user);
  const { name } = await fields();
  await waitFor(() => expect(document.activeElement).toBe(name));

  await close(user, view);

  await waitFor(() => expect(openTitles()).toEqual([]));
  await waitFor(() => expect(document.activeElement).toBe(registerButton()));
});

test.each([
  { list: 'con servidores', response: withServers, ready: server.name },
  { list: 'vacia', response: () => json(200, []), ready: 'Todavía no hay servidores. Registra el primero.' },
])('D3_por_enlace_directo_al_cerrar_el_foco_va_a_registrar_servidor (lista $list)', async ({ response, ready }) => {
  const user = userEvent.setup();
  stubBff({ list: response });
  renderApp('/servers/new');
  await signUpDialog();
  await screen.findByText(ready);
  const { name } = await fields();
  await waitFor(() => expect(document.activeElement).toBe(name));

  await user.click(screen.getByRole('button', { name: 'Cancelar' }));

  await waitFor(() => expect(document.activeElement).toBe(registerButton()));
});

test.each(ways)('D4_se_cierra_sin_guardar_y_al_volver_los_campos_estan_vacios ($way)', async ({ close }) => {
  const user = userEvent.setup();
  const view = await openFromList(user);
  await fill();

  await close(user, view);

  await waitFor(() => expect(view.router.state.location.pathname).toBe('/servers'));
  expect(openTitles()).toEqual([]);
  expect(view.bff.calls('POST', '/api/servers')).toHaveLength(0);
  await user.click(registerButton());
  await signUpDialog();
  const inputs = await fields();
  expect([inputs.name.value, inputs.url.value, inputs.credential.value]).toEqual(['', '', '']);
});

test('D4_tras_un_fallo_cerrar_y_volver_a_abrir_no_repite_el_alta_ni_conserva_el_aviso', async () => {
  const user = userEvent.setup();
  const { bff } = await openFromList(user, { list: withServers, register: () => failure(503, 20) });
  await fill();
  await user.click(submitButton());
  await screen.findByRole('alert');

  await user.keyboard('{Escape}');
  await waitFor(() => expect(openTitles()).toEqual([]));
  await user.click(registerButton());
  await signUpDialog();

  expect(screen.queryByRole('alert')).toBeNull();
  const inputs = await fields();
  expect([inputs.name.value, inputs.url.value, inputs.credential.value]).toEqual(['', '', '']);
  expect(bff.calls('POST', '/api/servers')).toHaveLength(1);
});

test('D5_un_clic_en_el_fondo_no_lo_cierra_ni_borra_lo_escrito', async () => {
  const user = userEvent.setup();
  const { router, dialog } = await openFromList(user);
  const inputs = await fill({ name: 'a medias' });

  // Un clic en el fondo de un <dialog> modal llega con el propio diálogo como destino.
  await user.click(dialog);
  await settle();

  expect(openTitles()).toEqual([signUp]);
  expect(router.state.location.pathname).toBe('/servers/new');
  expect(inputs.name.value).toBe('a medias');
});

test.each(ways)('D6_mientras_conecta_cerrar_abre_la_confirmacion_y_esc_cierra_solo_esa ($way)', async ({ close }) => {
  const user = userEvent.setup();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  const view = await startRegister(user);

  await close(user, view);

  await waitFor(() => expect(openDialog()).not.toBeNull());
  expect(openTitles().sort()).toEqual([leave, signUp].sort());
  // La última abierta es la que queda encima.
  expect(showModal.mock.contexts.at(-1)).toBe(openDialog());

  await user.keyboard('{Escape}');

  await waitFor(() => expect(openDialog()).toBeNull());
  await settle();
  expect(openTitles()).toEqual([signUp]);
  expect(view.router.state.location.pathname).toBe('/servers/new');
  expect(view.request.signal?.aborted).toBe(false);
  expect(screen.getByRole('button', { name: 'Conectando…' })).toBeTruthy();
});

test('D7_un_cierre_del_navegador_sin_nada_en_curso_lleva_a_servidores', async () => {
  const user = userEvent.setup();
  const { router, dialog } = await openFromList(user);

  act(() => dialog.close());

  await waitFor(() => expect(router.state.location.pathname).toBe('/servers'));
  expect(openTitles()).toEqual([]);
});

test('D7_un_cierre_del_navegador_mientras_conecta_deja_el_alta_modal_con_la_confirmacion_encima', async () => {
  const user = userEvent.setup();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  const { router, dialog, request } = await startRegister(user);
  showModal.mockClear();

  act(() => dialog.close());

  await waitFor(() => expect(openDialog()).not.toBeNull());
  await settle();
  expect(dialog.open).toBe(true);
  expect(showModal.mock.contexts).toContain(dialog);
  expect(showModal.mock.contexts.at(-1)).toBe(openDialog());
  expect(router.state.location.pathname).toBe('/servers/new');
  expect(request.signal?.aborted).toBe(false);
});

test('D7_si_el_navegador_cierra_los_dos_dialogos_a_la_vez_vuelven_los_dos', async () => {
  const user = userEvent.setup();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  const { router, dialog, request } = await startRegister(user);
  await user.keyboard('{Escape}');
  await waitFor(() => expect(openDialog()).not.toBeNull());
  const confirmation = openDialog()!;
  showModal.mockClear();

  // Primero el de encima, como hace el navegador.
  act(() => {
    confirmation.close();
    dialog.close();
  });

  await settle();
  expect(dialog.open).toBe(true);
  expect(openDialog()).not.toBeNull();
  expect(showModal.mock.contexts.at(-1)).toBe(openDialog());
  expect(router.state.location.pathname).toBe('/servers/new');
  expect(request.signal?.aborted).toBe(false);
});

test('D8_tras_el_alta_va_al_servidor_y_atras_vuelve_a_la_lista_sin_dialogo', async () => {
  const user = userEvent.setup();
  const { router } = await openFromList(user, { list: withServers, register: created });
  await fill();

  await user.click(submitButton());

  await waitFor(() => expect(router.state.location.pathname).toBe(`/servers/${newId}`));
  expect(openTitles()).toEqual([]);
  await act(() => router.navigate(-1));
  await waitFor(() => expect(router.state.location.pathname).toBe('/servers'));
  await screen.findByRole('link', { name: server.name });
  expect(openTitles()).toEqual([]);
});

test('D9_un_fallo_al_cargar_la_lista_no_impide_registrar', async () => {
  const user = userEvent.setup();
  const bff = stubBff({ list: () => json(500, {}), register: created });
  const { router } = renderApp('/servers/new');
  await signUpDialog();
  // La lista de debajo ya ha fallado.
  await screen.findByRole('button', { name: 'Reintentar' });
  await fill();

  await user.click(submitButton());

  await waitFor(() => expect(router.state.location.pathname).toBe(`/servers/${newId}`));
  expect(bff.calls('POST', '/api/servers')).toHaveLength(1);
});

test.each([2, 3])('D10_sin_el_rol_de_administrador_no_hay_dialogo_ni_peticiones (rol %s)', async (role) => {
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  const bff = stubBff({ roles: [role] });
  renderApp('/servers/new');

  expect(await screen.findByText('No tienes permiso para ver esta pantalla.')).toBeTruthy();
  expect(showModal).not.toHaveBeenCalled();
  expect(screen.queryByRole('dialog')).toBeNull();
  expect(bff.mock.mock.calls.filter(([input]) => String(input).includes('/api/servers'))).toHaveLength(0);
});
