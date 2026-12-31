import { act, screen, waitFor, within } from '@testing-library/react';
import { expect, test } from 'vitest';
import { json, renderApp, stubFetch } from './test/renderApp';

// Huecos de pruebas de la revisión de la historia 1.2: pantalla Servidor con el bff simulado.
const id = '0198c000-0000-7000-8000-000000000001';
const admin = { username: 'admin', displayName: 'Lucía', roles: [1] };
const sample = {
  id,
  name: 'Gestor de tareas',
  url: 'http://sample-server:8080/mcp',
  hasCredential: true,
  toolsReadAt: '2026-12-30T09:00:00Z',
  tools: [
    {
      id: 'id-create_task',
      name: 'create_task',
      description: 'Crea una tarea.',
      classification: 2,
      classificationSource: 2,
      policy: 2,
      policySource: 2,
    },
  ],
};

/** bff simulado: el usuario es administrador y `server` responde a GET /api/servers/{id}. */
function stubServer(server: () => Response) {
  return stubFetch(({ path }) => {
    if (path === '/api/auth/me') return json(200, admin);
    if (path === `/api/servers/${id}`) return server();
    return json(200, []);
  });
}

test('Revision_una_herramienta_normal_bloqueada_a_mano_muestra_normal_bloquear_y_Manual', async () => {
  stubServer(() => json(200, sample));
  renderApp(`/servers/${id}`);

  const cells = within((await screen.findByText('create_task')).closest('tr')!);
  const kind = cells.getByRole('combobox', { name: 'Clasificación de create_task' }) as HTMLSelectElement;
  expect(kind.selectedOptions[0].textContent).toBe('normal');
  const select = cells.getByRole('combobox', { name: 'Política de create_task' }) as HTMLSelectElement;
  expect(select.selectedOptions[0].textContent).toBe('bloquear');
  for (const control of [kind, select]) {
    expect(within(control.closest('td')!).getByText('Manual'), control.getAttribute('aria-label')!).toBeTruthy();
  }
  expect(cells.queryByText('Propuesta')).toBeNull();
});

test('Revision_si_falla_un_refresco_con_el_servidor_cargado_se_conserva_la_tabla', async () => {
  let works = true;
  const fetch = stubServer(() => (works ? json(200, sample) : json(500, {})));
  const requests = () => fetch.mock.calls.filter(([input]) => String(input).endsWith(`/api/servers/${id}`)).length;
  const { router } = renderApp(`/servers/${id}`);
  await screen.findByText('create_task');

  // Volver a la pantalla vuelve a pedir el servidor.
  works = false;
  await act(() => router.navigate('/settings'));
  await act(() => router.navigate(`/servers/${id}`));
  await waitFor(() => expect(requests()).toBe(2));
  // Deja que la respuesta del error llegue a la pantalla.
  await act(() => new Promise((resolve) => setTimeout(resolve, 50)));

  expect(screen.getByRole('table')).toBeTruthy();
  expect(screen.getByText('create_task')).toBeTruthy();
  expect(screen.queryByRole('button', { name: 'Reintentar' })).toBeNull();
});
