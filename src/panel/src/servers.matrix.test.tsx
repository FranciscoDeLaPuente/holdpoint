// Una prueba por fila de la I/O & Edge-Case Matrix de la spec 1.1.3.
import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { expect, test, vi } from 'vitest';
import { json, renderApp } from './test/renderApp';
import { created, dialogTitle, failure, fill, newId, openDialog, stubBff, submitButton, valid } from './test/servers';

const generic = 'No se pudo completar. Inténtalo de nuevo.';
const server = {
  id: newId,
  name: 'gestor-tareas',
  url: 'https://tareas.ejemplo.local/mcp',
  toolCount: 5,
  toolsReadAt: '2026-11-27T09:42:00Z',
};

// Deja pasar las promesas pendientes, para poder afirmar que algo NO ocurre.
const settle = () => act(() => new Promise<void>((resolve) => setTimeout(resolve, 20)));

async function expectFailedRegister(response: () => Response, text: string) {
  stubBff({ register: response });
  const view = renderApp('/servers/new');
  const inputs = await fill();
  await userEvent.click(submitButton());
  expect((await screen.findByRole('alert')).textContent).toContain(text);
  expect([inputs.name.value, inputs.url.value, inputs.credential.value]).toEqual([valid.name, valid.url, '']);
  view.unmount();
}

// Deja un alta en vuelo, llegando a /servers/new desde otras pantallas para poder volver con «Atrás».
async function startRegister(user: UserEvent) {
  const bff = stubBff();
  const view = renderApp('/settings');
  await screen.findByRole('heading', { level: 1, name: 'Ajustes' });
  await act(() => view.router.navigate('/servers'));
  await act(() => view.router.navigate('/servers/new'));
  await fill();
  await user.click(submitButton());
  await screen.findByRole('button', { name: 'Conectando…' });
  expect(bff.pending).toHaveLength(1);
  return { ...view, request: bff.pending[0] };
}

const navLink = (name: string) =>
  within(screen.getByRole('navigation', { name: 'Principal' })).getByRole('link', { name });

test('Matriz_otros_errores_del_alta_muestran_el_texto_de_su_code', async () => {
  await expectFailedRegister(
    () => failure(422, 3, 6),
    'El servidor respondió, pero no como servidor MCP: la respuesta no sigue el protocolo MCP. No se ha guardado nada.',
  );
  await expectFailedRegister(
    () => failure(409, 5),
    'El servidor ofrece una herramienta con un nombre que ya está en uso en la pasarela. No se ha guardado nada.',
  );
  await expectFailedRegister(() => failure(400, 19), 'No se pudo guardar: faltan datos o no son válidos.');
});

test('Matriz_un_fallo_sin_code_muestra_el_texto_generico', async () => {
  await expectFailedRegister(() => json(500, {}), generic);
  await expectFailedRegister(() => new Response('<html>Bad Gateway</html>', { status: 502 }), generic);
  await expectFailedRegister(() => {
    throw new TypeError('Failed to fetch');
  }, generic);
});

test('Matriz_code_2_o_3_sin_reason_conocido_dice_error_inesperado', async () => {
  for (const reason of [undefined, 99]) {
    await expectFailedRegister(
      () => failure(422, 2, reason),
      'No se pudo conectar con el servidor: error inesperado. No se ha guardado nada.',
    );
    await expectFailedRegister(
      () => failure(422, 3, reason),
      'El servidor respondió, pero no como servidor MCP: error inesperado. No se ha guardado nada.',
    );
  }
});

test('Matriz_un_campo_con_solo_espacios_desactiva_registrar', async () => {
  stubBff();
  renderApp('/servers/new');
  for (const field of ['name', 'url', 'credential'] as const) {
    await fill({ [field]: '   ' });
    expect(submitButton().disabled, field).toBe(true);
  }
});

test('Matriz_interrumpir_el_alta_corta_la_peticion_y_se_queda_en_la_pantalla_elegida', async () => {
  const user = userEvent.setup();
  type Router = Awaited<ReturnType<typeof startRegister>>['router'];
  const exits: { name: string; target: string; leave: (router: Router) => Promise<void> }[] = [
    { name: 'Cancelar', target: '/servers', leave: () => user.click(screen.getByRole('button', { name: 'Cancelar' })) },
    { name: 'enlace', target: '/settings', leave: () => user.click(navLink('Ajustes')) },
    { name: 'Atrás', target: '/servers', leave: (router) => act(() => router.navigate(-1)) },
  ];
  for (const { name, target, leave } of exits) {
    const { router, request, unmount } = await startRegister(user);
    await leave(router);
    const interrupt = await screen.findByRole('button', { name: 'Interrumpir y salir' });
    expect(router.state.location.pathname, name).toBe('/servers/new');

    await user.click(interrupt);

    await waitFor(() => expect(router.state.location.pathname, name).toBe(target));
    expect(request.signal?.aborted, name).toBe(true);
    request.respond(created());
    await settle();
    expect(router.state.location.pathname, name).toBe(target);
    expect(openDialog(), name).toBeNull();
    unmount();
  }
});

test('Matriz_seguir_esperando_o_esc_cierra_el_dialogo_sin_cortar_la_peticion', async () => {
  const user = userEvent.setup();
  const closers = [
    { name: 'botón', close: () => user.click(screen.getByRole('button', { name: 'Seguir esperando' })) },
    { name: 'Esc', close: () => user.keyboard('{Escape}') },
  ];
  for (const { name, close } of closers) {
    const { router, request, unmount } = await startRegister(user);
    await user.click(screen.getByRole('button', { name: 'Cancelar' }));
    await screen.findByRole('dialog', { name: '¿Salir del alta?' });

    await close();

    await waitFor(() => expect(openDialog(), name).toBeNull());
    await settle();
    expect(router.state.location.pathname, name).toBe('/servers/new');
    expect(request.signal?.aborted, name).toBe(false);
    unmount();
  }
});

test('Matriz_una_respuesta_con_el_dialogo_abierto_lo_cierra_y_sigue_como_sin_el', async () => {
  const user = userEvent.setup();

  const success = await startRegister(user);
  await user.click(screen.getByRole('button', { name: 'Cancelar' }));
  await screen.findByRole('dialog', { name: '¿Salir del alta?' });
  success.request.respond(created());
  await waitFor(() => expect(success.router.state.location.pathname).toBe(`/servers/${newId}`));
  expect(openDialog()).toBeNull();
  success.unmount();

  const error = await startRegister(user);
  await user.click(screen.getByRole('button', { name: 'Cancelar' }));
  await screen.findByRole('dialog', { name: '¿Salir del alta?' });
  error.request.respond(failure(503, 20));
  expect((await screen.findByRole('alert')).textContent).toContain(
    'No se pudo llegar a la pasarela. No se ha guardado nada.',
  );
  await waitFor(() => expect(openDialog()).toBeNull());
  expect(error.router.state.location.pathname).toBe('/servers/new');
});

test('Matriz_ir_a_login_mientras_conecta_no_abre_el_dialogo_y_corta_la_peticion', async () => {
  const user = userEvent.setup();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');

  const signOut = await startRegister(user);
  await user.click(screen.getByRole('button', { name: 'Salir' }));
  await waitFor(() => expect(signOut.router.state.location.pathname).toBe('/login'));
  await waitFor(() => expect(signOut.request.signal?.aborted).toBe(true));
  expect(openDialog()).toBeNull();
  signOut.unmount();

  // Con un 401 la propia alta ya ha terminado: no queda petición que cortar.
  const expired = await startRegister(user);
  expired.request.respond(failure(401, 13));
  await waitFor(() => expect(expired.router.state.location.pathname).toBe('/login'));
  expect(openDialog()).toBeNull();

  // Se abre el alta, pero nunca la confirmación.
  const titles = showModal.mock.contexts.map((dialog) => dialogTitle(dialog as Element));
  expect(titles).not.toContain('¿Salir del alta?');
});

test('Matriz_la_lista_cargando_muestra_filas_esqueleto', async () => {
  stubBff({ list: () => new Promise<Response>(() => {}) });
  renderApp('/servers');
  expect(await screen.findByRole('status', { name: 'Cargando' })).toBeTruthy();
});

test('Matriz_un_error_al_cargar_muestra_reintentar_que_vuelve_a_pedir_la_lista', async () => {
  const user = userEvent.setup();
  const failures: [string, () => Response][] = [
    ['500', () => json(500, {})],
    [
      'red caída',
      () => {
        throw new TypeError('Failed to fetch');
      },
    ],
    ['200 que no es una lista', () => json(200, { username: 'admin', displayName: 'Lucía', roles: [1] })],
  ];
  for (const [name, broken] of failures) {
    let works = false;
    const bff = stubBff({ list: () => (works ? json(200, [server]) : broken()) });
    const view = renderApp('/servers');
    // Los fallos que no son de la API se reintentan solos (1 s y 2 s) antes de dar el error.
    expect(await screen.findByText(generic, {}, { timeout: 6000 }), name).toBeTruthy();
    expect(screen.getByRole('navigation', { name: 'Principal' }), name).toBeTruthy();
    const before = bff.calls('GET', '/api/servers').length;

    works = true;
    await user.click(screen.getByRole('button', { name: 'Reintentar' }));

    expect(await screen.findByRole('link', { name: server.name }), name).toBeTruthy();
    expect(bff.calls('GET', '/api/servers').length, name).toBeGreaterThan(before);
    view.unmount();
  }
}, 30000);

test('Matriz_si_falla_un_refresco_con_la_lista_cargada_se_conserva', async () => {
  let works = true;
  const bff = stubBff({ list: () => (works ? json(200, [server]) : json(500, {})) });
  const { router } = renderApp('/servers');
  await screen.findByRole('link', { name: server.name });

  // Volver a la pantalla vuelve a pedir la lista.
  works = false;
  await act(() => router.navigate('/settings'));
  await act(() => router.navigate('/servers'));
  await waitFor(() => expect(bff.calls('GET', '/api/servers')).toHaveLength(2));
  await settle();

  expect(screen.getByRole('link', { name: server.name })).toBeTruthy();
  expect(screen.queryByRole('button', { name: 'Reintentar' })).toBeNull();
});
