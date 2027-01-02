import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { expect, test } from 'vitest';
import { json, problem, renderApp, stubFetch } from './test/renderApp';

// Historia 1.2: pantalla Servidor (/servers/:id) con el bff simulado.
const id = '0198c000-0000-7000-8000-000000000001';
const url = 'http://sample-server:8080/mcp';
const admin = { username: 'admin', displayName: 'Lucía', roles: [1] };

const tool = (name: string, description: string | null, classification: number, policy: number) => ({
  id: `id-${name}`,
  name,
  description,
  classification,
  classificationSource: 1,
  policy,
  policySource: 1,
});

const sample = {
  id,
  name: 'Gestor de tareas',
  url,
  hasCredential: true,
  toolsReadAt: '2026-12-30T09:00:00Z',
  tools: [
    tool('delete_task', 'Borra una tarea.', 3, 3),
    tool('edit_task', 'Cambia una tarea.', 4, 3),
    tool('list_tasks', 'Lista las tareas.', 1, 1),
  ],
};

/** bff simulado: el usuario es administrador y `server` responde a GET /api/servers/{id}. */
function stubServer(server: () => Response | Promise<Response>) {
  return stubFetch(({ path }) => {
    if (path === '/api/auth/me') return json(200, admin);
    if (path === `/api/servers/${id}`) return server();
    return problem(404, 19, 'invalid_request');
  });
}

/** Fila de la tabla que contiene la herramienta. */
async function row(name: string) {
  return (await screen.findByText(name)).closest('tr')!;
}

test('AC3_un_Admin_ve_el_servidor_de_ejemplo_con_su_credencial_y_cada_herramienta', async () => {
  stubServer(() => json(200, sample));
  const first = renderApp(`/servers/${id}`);

  const expected: [string, string, string, string][] = [
    ['list_tasks', 'Lista las tareas.', 'solo lectura', 'permitir'],
    ['delete_task', 'Borra una tarea.', 'destructiva', 'pedir aprobación'],
    ['edit_task', 'Cambia una tarea.', 'sin anotar', 'pedir aprobación'],
  ];
  for (const [name, description, classification, policy] of expected) {
    const cells = within(await row(name));
    for (const text of [description, 'Propuesta']) {
      expect(cells.getByText(text), `${name}: ${text}`).toBeTruthy();
    }
    const kind = cells.getByRole('combobox', { name: `Clasificación de ${name}` }) as HTMLSelectElement;
    expect(kind.selectedOptions[0].textContent, `${name}: clasificación`).toBe(classification);
    const select = cells.getByRole('combobox', { name: `Política de ${name}` }) as HTMLSelectElement;
    expect(select.selectedOptions[0].textContent, `${name}: política`).toBe(policy);
  }
  expect(screen.getByText('Gestor de tareas')).toBeTruthy();
  expect(screen.getByText(url)).toBeTruthy();
  expect(screen.getByText('Credencial guardada')).toBeTruthy();
  first.unmount();

  stubServer(() => json(200, { ...sample, hasCredential: false }));
  renderApp(`/servers/${id}`);
  expect(await screen.findByText('Sin credencial')).toBeTruthy();
  expect(screen.queryByText('Credencial guardada')).toBeNull();
});

test('AC4b_un_404_muestra_que_no_existe_con_enlace_a_la_lista_y_sin_reintentar', async () => {
  stubServer(() => problem(404, 6, 'server_not_found'));
  renderApp(`/servers/${id}`);

  expect(await screen.findByText('No existe este servidor')).toBeTruthy();
  const links = within(screen.getByRole('main')).getAllByRole('link');
  expect(links.map((link) => link.getAttribute('href'))).toContain('/servers');
  expect(screen.queryByRole('button', { name: 'Reintentar' })).toBeNull();
});

test('Matriz_una_herramienta_sin_descripcion_deja_la_celda_vacia', async () => {
  stubServer(() => json(200, { ...sample, tools: [tool('list_tasks', null, 1, 1)] }));
  renderApp(`/servers/${id}`);

  const cells = within(await row('list_tasks')).getAllByRole('cell');
  expect(cells.filter((cell) => cell.textContent === '')).toHaveLength(1);
});

test('Matriz_cargando_muestra_el_esqueleto', async () => {
  stubServer(() => new Promise<Response>(() => {}));
  renderApp(`/servers/${id}`);

  await screen.findByRole('heading', { level: 1, name: 'Servidor' });
  expect(await screen.findByRole('status', { name: 'Cargando' })).toBeTruthy();
});

test.each([
  ['un_500', () => problem(500, 0, 'error')],
  ['la_red_caida', () => Promise.reject<Response>(new TypeError('Failed to fetch'))],
  ['un_200_sin_lista_tools', () => json(200, { ...sample, tools: undefined })],
])(
  'Matriz_error_al_cargar_con_%s_muestra_el_aviso_y_Reintentar_vuelve_a_pedirlo',
  async (_, response) => {
    const fetch = stubServer(response);
    renderApp(`/servers/${id}`);
    const requests = () => fetch.mock.calls.filter(([input]) => String(input).endsWith(`/api/servers/${id}`)).length;

    // Los errores que no son de la API se reintentan solos antes de mostrarse.
    expect(
      await screen.findByText('No se pudo completar. Inténtalo de nuevo.', undefined, { timeout: 8000 }),
    ).toBeTruthy();
    const nav = screen.getByRole('navigation', { name: 'Principal' });
    expect(within(nav).getByRole('link', { name: 'Servidores' })).toBeTruthy();

    const before = requests();
    fireEvent.click(screen.getByRole('button', { name: 'Reintentar' }));
    await waitFor(() => expect(requests()).toBeGreaterThan(before));
  },
  15000,
);

test('Matriz_un_servidor_sin_herramientas_muestra_el_mensaje_en_lugar_de_la_tabla', async () => {
  stubServer(() => json(200, { ...sample, tools: [] }));
  renderApp(`/servers/${id}`);

  expect(await screen.findByText('Este servidor no ofrece herramientas.')).toBeTruthy();
  expect(screen.queryByRole('table')).toBeNull();
});
