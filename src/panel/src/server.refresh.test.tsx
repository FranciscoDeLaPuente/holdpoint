import { fireEvent, screen, waitFor } from '@testing-library/react';
import { expect, test } from 'vitest';
import { json, problem, renderApp, stubFetch } from './test/renderApp';

// Historia 1.3: «Volver a leer herramientas» en la pantalla Servidor, con el bff simulado.
const id = '0198c000-0000-7000-8000-000000000001';
const admin = { username: 'admin', displayName: 'Lucía', roles: [1] };
const buttonName = 'Volver a leer herramientas';

const tool = (name: string) => ({
  id: `id-${name}`,
  name,
  description: null,
  classification: 1,
  classificationSource: 1,
  policy: 1,
  policySource: 1,
});

const sample = {
  id,
  name: 'Gestor de tareas',
  url: 'http://sample-server:8080/mcp',
  hasCredential: true,
  toolsReadAt: '2026-12-30T09:00:00Z',
  tools: [tool('delete_task'), tool('list_tasks')],
};

const refreshed = (added: string[], retired: string[], changed: string[], server = sample) =>
  json(200, { added, retired, changed, server });

/** bff simulado: GET del servidor y POST de su relectura. */
function stubServer(refresh: () => Response | Promise<Response>, server: typeof sample = sample) {
  return stubFetch(({ method, path }) => {
    if (path === '/api/auth/me') return json(200, admin);
    if (method === 'GET' && path === `/api/servers/${id}`) return json(200, server);
    if (method === 'POST' && path === `/api/servers/${id}/refresh`) return refresh();
    return problem(404, 19, 'invalid_request');
  });
}

/** Abre la pantalla y pulsa el botón. */
async function open() {
  const view = renderApp(`/servers/${id}`);
  fireEvent.click(await screen.findByRole('button', { name: buttonName }));
  return view;
}

const button = () => screen.getByRole('button', { name: buttonName }) as HTMLButtonElement;

test('AC2_la_herramienta_retirada_desaparece_de_la_tabla', async () => {
  stubServer(() => refreshed([], ['delete_task'], [], { ...sample, tools: [tool('list_tasks')] }));
  await open();

  await waitFor(() => expect(screen.queryByText('delete_task')).toBeNull());
  expect(screen.getByText('list_tasks')).toBeTruthy();
});

test('AC6_un_fallo_muestra_el_texto_de_relectura_y_conserva_la_tabla', async () => {
  const cases: [number, number | undefined, boolean, string][] = [
    [2, 1, true, 'No se pudo conectar con el servidor: tiempo de espera agotado tras 10 s. No se ha cambiado nada.'],
    [22, undefined, true, 'El servidor no aceptó la credencial. No se ha cambiado nada.'],
    [22, undefined, false, 'El servidor pide una credencial. No se ha cambiado nada.'],
  ];
  for (const [code, reason, hasCredential, text] of cases) {
    stubServer(
      () =>
        new Response(JSON.stringify({ type: 'about:blank', title: 'error', status: 422, code, reason }), {
          status: 422,
          headers: { 'Content-Type': 'application/problem+json' },
        }),
      { ...sample, hasCredential },
    );
    const view = await open();

    expect(await screen.findByText(text)).toBeTruthy();
    expect(screen.getByRole('table')).toBeTruthy();
    expect(screen.getByText('delete_task')).toBeTruthy();
    view.unmount();
  }
});

test('AC7_el_resumen_dice_solo_las_partes_que_no_son_cero_o_Sin_cambios', async () => {
  const replies: [string[], string[], string[], string][] = [
    [['a', 'b'], ['c'], [], '2 nuevas, 1 retirada'],
    [[], [], ['list_tasks'], '1 cambiada'],
    [[], [], [], 'Sin cambios'],
  ];
  let next = 0;
  stubServer(() => {
    const [added, retired, changed] = replies[next++];
    return refreshed(added, retired, changed);
  });
  renderApp(`/servers/${id}`);
  await screen.findByRole('button', { name: buttonName });

  for (const [, , , summary] of replies) {
    await waitFor(() => expect(button().disabled).toBe(false));
    fireEvent.click(button());
    expect(await screen.findByText(summary)).toBeTruthy();
  }
});

test('Matriz_un_404_al_releer_pasa_a_No_existe_este_servidor', async () => {
  stubServer(() => problem(404, 6, 'server_not_found'));
  await open();

  expect(await screen.findByText('No existe este servidor')).toBeTruthy();
});

test('Matriz_con_la_gateway_caida_dice_que_no_se_ha_cambiado_nada', async () => {
  stubServer(() => problem(503, 20, 'gateway_unavailable'));
  await open();

  expect(await screen.findByText('No se pudo llegar a la pasarela. No se ha cambiado nada.')).toBeTruthy();
  expect(screen.getByRole('table')).toBeTruthy();
});

test('Matriz_leyendo_el_boton_esta_desactivado_y_la_tabla_sigue_visible', async () => {
  stubServer(() => new Promise<Response>(() => {}));
  await open();

  await waitFor(() => expect(button().disabled).toBe(true));
  expect(screen.getByRole('table')).toBeTruthy();
  expect(screen.getByText('delete_task')).toBeTruthy();
});
