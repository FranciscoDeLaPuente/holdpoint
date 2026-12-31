import { focusManager } from '@tanstack/react-query';
import { act, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, expect, test } from 'vitest';
import { json, problem, renderApp, stubFetch } from './test/renderApp';

// Historia 1.3: huecos de pruebas que encontró la revisión.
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

const server = (names: string[]) => ({
  id,
  name: 'Gestor de tareas',
  url: 'http://sample-server:8080/mcp',
  hasCredential: true,
  toolsReadAt: '2026-12-30T09:00:00Z',
  tools: names.map(tool),
});

const before = server(['delete_task', 'list_tasks']);
const after = server(['list_tasks', 'purge_tasks']);

afterEach(() => focusManager.setFocused(undefined));

test('Revision_un_GET_anterior_a_la_relectura_que_llega_despues_no_cambia_la_tabla', async () => {
  let gets = 0;
  let answerOldGet: (response: Response) => void = () => {};
  stubFetch(({ method, path }) => {
    if (path === '/api/auth/me') return json(200, admin);
    if (method === 'GET' && path === `/api/servers/${id}`) {
      gets += 1;
      if (gets === 1) return json(200, before);
      return new Promise<Response>((resolve) => {
        answerOldGet = resolve;
      });
    }
    if (method === 'POST' && path === `/api/servers/${id}/refresh`) {
      return json(200, { added: ['purge_tasks'], retired: ['delete_task'], changed: [], server: after });
    }
    return problem(404, 19, 'invalid_request');
  });
  renderApp(`/servers/${id}`);
  await screen.findByRole('button', { name: buttonName });

  // Al volver a la pestaña sale otro GET, que queda en vuelo.
  act(() => {
    focusManager.setFocused(false);
    focusManager.setFocused(true);
  });
  await waitFor(() => expect(gets).toBe(2));
  fireEvent.click(screen.getByRole('button', { name: buttonName }));
  expect(await screen.findByText('purge_tasks')).toBeTruthy();

  await act(async () => {
    answerOldGet(json(200, before));
    await new Promise((resolve) => setTimeout(resolve, 50));
  });

  expect(screen.getByText('purge_tasks')).toBeTruthy();
  expect(screen.queryByText('delete_task')).toBeNull();
});

test('Revision_tras_un_503_vuelve_a_pedir_el_servidor_y_conserva_el_mensaje_de_error', async () => {
  let refreshed = false;
  stubFetch(({ method, path }) => {
    if (path === '/api/auth/me') return json(200, admin);
    if (method === 'GET' && path === `/api/servers/${id}`) return json(200, refreshed ? after : before);
    if (method === 'POST' && path === `/api/servers/${id}/refresh`) {
      // La gateway pudo guardar aunque el bff no llegara a saberlo.
      refreshed = true;
      return problem(503, 20, 'gateway_unavailable');
    }
    return problem(404, 19, 'invalid_request');
  });
  renderApp(`/servers/${id}`);
  fireEvent.click(await screen.findByRole('button', { name: buttonName }));

  expect(await screen.findByText('purge_tasks')).toBeTruthy();
  expect(screen.queryByText('delete_task')).toBeNull();
  expect(screen.getByText('No se pudo llegar a la pasarela. No se ha cambiado nada.')).toBeTruthy();
});
