import { fireEvent, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { json, problem, renderApp, stubFetch } from './test/renderApp';

// Historia 1.3: textos de relectura de EXPERIENCE.md que no cubre ningún criterio.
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
      id: 'id-list_tasks',
      name: 'list_tasks',
      description: null,
      classification: 1,
      classificationSource: 1,
      policy: 1,
      policySource: 1,
    },
  ],
};

test('Regla_los_errores_code_3_y_5_al_releer_dicen_que_no_se_ha_cambiado_nada', async () => {
  const cases: [number, number, number | undefined, string][] = [
    [
      422,
      3,
      6,
      'El servidor respondió, pero no como servidor MCP: la respuesta no sigue el protocolo MCP. No se ha cambiado nada.',
    ],
    [
      409,
      5,
      undefined,
      'El servidor ofrece una herramienta con un nombre que ya está en uso en la pasarela. No se ha cambiado nada.',
    ],
  ];
  for (const [status, code, reason, text] of cases) {
    stubFetch(({ method, path }) => {
      if (path === '/api/auth/me') return json(200, admin);
      if (method === 'GET' && path === `/api/servers/${id}`) return json(200, sample);
      if (method === 'POST' && path === `/api/servers/${id}/refresh`) {
        return new Response(JSON.stringify({ type: 'about:blank', title: 'error', status, code, reason }), {
          status,
          headers: { 'Content-Type': 'application/problem+json' },
        });
      }
      return problem(404, 19, 'invalid_request');
    });
    const view = renderApp(`/servers/${id}`);
    fireEvent.click(await screen.findByRole('button', { name: 'Volver a leer herramientas' }));

    expect(await screen.findByText(text)).toBeTruthy();
    expect(screen.getByRole('table')).toBeTruthy();
    view.unmount();
  }
});
