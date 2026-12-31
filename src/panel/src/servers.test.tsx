// Una prueba por criterio de aceptación de la spec 1.1.3 (el AC-24, en catalog.servers.test.tsx).
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test, vi } from 'vitest';
import { json, renderApp } from './test/renderApp';
import { created, describedText, failure, fields, fill, newId, stubBff, submitButton, valid } from './test/servers';

// La fecha se muestra en la zona horaria del navegador: se fija una para que la prueba no dependa del equipo.
vi.hoisted(() => {
  process.env.TZ = 'Europe/Madrid';
});

// Envía el formulario con los datos válidos y comprueba el aviso.
async function expectAlertAfterSubmit(response: () => Response, text: string) {
  stubBff({ register: response });
  const view = renderApp('/servers/new');
  const inputs = await fill();
  await userEvent.click(submitButton());
  expect((await screen.findByRole('alert')).textContent).toContain(text);
  return { inputs, view };
}

test('AC1_con_un_201_envia_nombre_url_y_credencial_y_navega_al_servidor', async () => {
  const bff = stubBff({ register: created });
  const { router } = renderApp('/servers/new');
  await fill();

  await userEvent.click(submitButton());

  await waitFor(() => expect(router.state.location.pathname).toBe(`/servers/${newId}`));
  const posts = bff.calls('POST', '/api/servers');
  expect(posts).toHaveLength(1);
  expect(JSON.parse(posts[0][1]!.body as string)).toEqual(valid);
});

test('AC2_un_422_con_code_2_muestra_cada_motivo_conserva_nombre_y_url_y_vacia_la_credencial', async () => {
  const reasons = [
    'tiempo de espera agotado tras 10 s',
    'el servidor rechazó la conexión',
    'no se encuentra el nombre del servidor',
    'falló el certificado o la conexión segura',
    'el servidor respondió con un error HTTP',
    'la respuesta no sigue el protocolo MCP',
    'error inesperado',
    'no hay una versión de MCP común',
  ];
  for (const [index, reason] of reasons.entries()) {
    const { inputs, view } = await expectAlertAfterSubmit(
      () => failure(422, 2, index + 1),
      `No se pudo conectar con el servidor: ${reason}. No se ha guardado nada.`,
    );
    expect([inputs.name.value, inputs.url.value, inputs.credential.value]).toEqual([valid.name, valid.url, '']);
    view.unmount();
  }
});

test('AC3_un_422_con_code_22_muestra_que_el_servidor_no_acepto_la_credencial', async () => {
  await expectAlertAfterSubmit(() => failure(422, 22), 'El servidor no aceptó la credencial. No se ha guardado nada.');
});

test('AC6_un_409_con_code_4_describe_el_campo_nombre_como_invalido_sin_aviso_general', async () => {
  stubBff({ register: () => failure(409, 4) });
  renderApp('/servers/new');
  const { name } = await fill();

  await userEvent.click(submitButton());

  await waitFor(() => expect(describedText(name)).toBe('Ya hay un servidor con ese nombre.'));
  expect(name.getAttribute('aria-invalid')).toBe('true');
  expect(screen.queryByRole('alert')).toBeNull();
});

test('AC9_un_503_con_code_20_muestra_que_no_se_pudo_llegar_a_la_pasarela', async () => {
  await expectAlertAfterSubmit(() => failure(503, 20), 'No se pudo llegar a la pasarela. No se ha guardado nada.');
});

test('AC10_registrar_exige_los_tres_campos_y_sus_longitudes_muestra_conectando_y_cancelar_vuelve', async () => {
  const user = userEvent.setup();
  const bff = stubBff();
  const limits = { name: 100, url: 2048, credential: 4096 };
  const names = ['name', 'url', 'credential'] as const;

  const first = renderApp('/servers/new');
  await fields();
  expect(submitButton().disabled, 'sin nada escrito').toBe(true);
  for (const missing of ['name', 'url'] as const) {
    await fill({ [missing]: '' });
    expect(submitButton().disabled, `falta ${missing}`).toBe(true);
  }
  await fill({ credential: '' });
  expect(submitButton().disabled, 'sin credencial').toBe(false);

  // En el límite, activo; con un carácter más, escrito con el teclado, desactivado y con su mensaje.
  const atLimits = {
    name: 'n'.repeat(limits.name),
    url: 'u'.repeat(limits.url),
    credential: 'c'.repeat(limits.credential),
  };
  for (const field of names) {
    const inputs = await fill(atLimits);
    expect(submitButton().disabled, `${field} en su límite`).toBe(false);
    await user.type(inputs[field], 'x');
    expect(submitButton().disabled, `${field} pasado`).toBe(true);
    expect(describedText(inputs[field]), field).toBe(`Máximo ${limits[field]} caracteres.`);
  }

  // «Cancelar» sin nada en curso.
  await fill();
  await user.click(screen.getByRole('button', { name: 'Cancelar' }));
  await waitFor(() => expect(first.router.state.location.pathname).toBe('/servers'));
  expect(bff.calls('POST', '/api/servers')).toHaveLength(0);
  first.unmount();

  // Mientras espera.
  renderApp('/servers/new');
  await fill();
  await user.click(submitButton());
  const connecting = (await screen.findByRole('button', { name: 'Conectando…' })) as HTMLButtonElement;
  expect(connecting.disabled).toBe(true);
});

test('AC11_la_lista_muestra_nombre_url_herramientas_y_ultima_lectura_o_el_estado_vacio', async () => {
  const user = userEvent.setup();
  const servers = [
    {
      id: '0198c000-0000-7000-8000-00000000000a',
      name: 'gestor-tareas',
      url: 'https://tareas.ejemplo.local/mcp',
      toolCount: 5,
      toolsReadAt: '2026-11-27T09:42:00Z',
    },
    {
      id: '0198c000-0000-7000-8000-00000000000b',
      name: 'notas',
      url: 'https://notas.ejemplo.local/mcp',
      toolCount: 12,
      toolsReadAt: '2026-12-15T13:07:00Z',
    },
  ];
  const dates = ['27 nov 2026, 10:42', '15 dic 2026, 14:07'];
  const text = (element: Element) => element.textContent?.replace(/\s+/g, ' ').trim();

  stubBff({ list: () => json(200, servers) });
  const withServers = renderApp('/servers');
  const table = await screen.findByRole('table');
  expect(within(table).getAllByRole('columnheader').map(text)).toEqual([
    'Nombre',
    'URL',
    'Herramientas',
    'Última lectura',
  ]);
  const rows = within(table).getAllByRole('row').slice(1);
  expect(rows).toHaveLength(2);
  servers.forEach((server, i) => {
    const link = within(rows[i]).getByRole('link', { name: server.name });
    expect(link.getAttribute('href')).toBe(`/servers/${server.id}`);
    expect([...rows[i].querySelectorAll('td, th')].map(text)).toEqual([
      server.name,
      server.url,
      String(server.toolCount),
      dates[i],
    ]);
  });
  await user.click(screen.getByRole('button', { name: 'Registrar servidor' }));
  await waitFor(() => expect(withServers.router.state.location.pathname).toBe('/servers/new'));
  withServers.unmount();

  stubBff({ list: () => json(200, []) });
  const empty = renderApp('/servers');
  expect(await screen.findByText('Todavía no hay servidores. Registra el primero.')).toBeTruthy();
  fireEvent.click(screen.getByRole('button', { name: 'Registrar servidor' }));
  await waitFor(() => expect(empty.router.state.location.pathname).toBe('/servers/new'));
});

test('AC13_sin_el_rol_admin_no_hay_permiso_ni_servidores_en_la_navegacion_ni_peticiones', async () => {
  for (const role of [2, 3]) {
    for (const path of ['/servers', '/servers/new']) {
      const bff = stubBff({ roles: [role] });
      const view = renderApp(path);
      expect(await screen.findByText('No tienes permiso para ver esta pantalla.'), `${role} ${path}`).toBeTruthy();
      const nav = screen.getByRole('navigation', { name: 'Principal' });
      expect(within(nav).queryByRole('link', { name: 'Servidores' }), `${role} ${path}`).toBeNull();
      expect(bff.mock.mock.calls.filter(([input]) => String(input).includes('/api/servers'))).toHaveLength(0);
      view.unmount();
    }
  }
});

test('AC23_cancelar_mientras_conecta_no_cambia_de_pantalla_y_abre_el_dialogo_modal', async () => {
  const user = userEvent.setup();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  stubBff();
  const { router } = renderApp('/servers/new');
  await fill();
  await user.click(submitButton());
  await screen.findByRole('button', { name: 'Conectando…' });

  await user.click(screen.getByRole('button', { name: 'Cancelar' }));

  const dialog = await screen.findByRole('dialog', { name: '¿Salir del alta?' });
  // El del alta y el de la confirmación.
  expect(showModal).toHaveBeenCalledTimes(2);
  expect(router.state.location.pathname).toBe('/servers/new');
  expect(within(dialog).getByText('Se interrumpirá el intento de conexión con el servidor.')).toBeTruthy();
  expect(document.activeElement).toBe(within(dialog).getByRole('button', { name: 'Seguir esperando' }));
  expect(within(dialog).getByRole('button', { name: 'Interrumpir y salir' })).toBeTruthy();
});
