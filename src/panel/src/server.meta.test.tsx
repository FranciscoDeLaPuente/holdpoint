import { fireEvent, screen, waitFor } from '@testing-library/react';
import { expect, test } from 'vitest';
import { formatDateTime } from './i18n/format';
import { json, problem, renderApp, stubFetch } from './test/renderApp';

// Issue #97: número de herramientas y última lectura en la ficha del servidor, con el bff simulado.
const id = '0198c000-0000-7000-8000-000000000001';
const url = 'http://sample-server:8080/mcp';
const admin = { username: 'admin', displayName: 'Lucía', roles: [1] };

const tool = (name: string) => ({
  id: `id-${name}`,
  name,
  description: null,
  classification: 1,
  classificationSource: 1,
  policy: 1,
  policySource: 1,
});

const tools = (count: number) => Array.from({ length: count }, (_, index) => tool(`tool_${index}`));

const sample = {
  id,
  name: 'Gestor de tareas',
  url,
  hasCredential: true,
  toolsReadAt: '2026-12-30T09:00:00Z',
  tools: tools(2),
};

// Con `formatDateTime`, el de la lista de Servidores, lo esperado sale en la zona horaria de cada máquina.
const lastRead = (iso: string) => `Última lectura: ${formatDateTime(iso)}`;

/** bff simulado: GET del servidor y POST de su relectura. */
function stubServer(server: typeof sample, refresh?: () => Response) {
  return stubFetch(({ method, path }) => {
    if (path === '/api/auth/me') return json(200, admin);
    if (method === 'GET' && path === `/api/servers/${id}`) return json(200, server);
    if (method === 'POST' && path === `/api/servers/${id}/refresh` && refresh) return refresh();
    return problem(404, 19, 'invalid_request');
  });
}

const refreshButton = () => screen.findByRole('button', { name: 'Volver a leer herramientas' });

test('F1_bajo_el_nombre_salen_la_url_el_numero_la_ultima_lectura_y_la_credencial_en_ese_orden', async () => {
  for (const [hasCredential, credential] of [
    [true, 'Credencial guardada'],
    [false, 'Sin credencial'],
  ] as const) {
    stubServer({ ...sample, hasCredential });
    const view = renderApp(`/servers/${id}`);

    const texts = [sample.name, url, '2 herramientas', lastRead(sample.toolsReadAt), credential];
    await screen.findByText(sample.name);
    const nodes = texts.map((text) => screen.getByText(text));
    for (let index = 1; index < nodes.length; index++) {
      expect(
        nodes[index - 1].compareDocumentPosition(nodes[index]) & Node.DOCUMENT_POSITION_FOLLOWING,
        `${texts[index]} va después de ${texts[index - 1]}`,
      ).toBeTruthy();
    }
    view.unmount();
  }
});

test('F2_el_numero_de_herramientas_concuerda_con_la_longitud_de_tools', async () => {
  for (const [count, text] of [
    [0, '0 herramientas'],
    [1, '1 herramienta'],
    [5, '5 herramientas'],
  ] as const) {
    stubServer({ ...sample, tools: tools(count) });
    const view = renderApp(`/servers/${id}`);

    await screen.findByText(sample.name);
    expect(screen.getByText(text)).toBeTruthy();
    view.unmount();
  }
});

test('F3_la_ultima_lectura_es_toolsReadAt_con_el_formato_de_la_lista', async () => {
  const toolsReadAt = '2026-11-27T09:42:00Z';
  stubServer({ ...sample, toolsReadAt });
  renderApp(`/servers/${id}`);

  await screen.findByText(sample.name);
  expect(screen.getByText(lastRead(toolsReadAt))).toBeTruthy();
});

test('F4_tras_releer_salen_los_datos_de_la_respuesta_y_si_falla_siguen_igual', async () => {
  const server = { ...sample, toolsReadAt: '2026-12-31T16:30:00Z', tools: tools(3) };
  stubServer(sample, () => json(200, { added: ['tool_2'], retired: [], changed: [], server }));
  const first = renderApp(`/servers/${id}`);
  fireEvent.click(await refreshButton());

  await waitFor(() => expect(screen.getByText('3 herramientas')).toBeTruthy());
  expect(screen.getByText(lastRead(server.toolsReadAt))).toBeTruthy();
  expect(screen.queryByText('2 herramientas')).toBeNull();
  expect(screen.queryByText(lastRead(sample.toolsReadAt))).toBeNull();
  first.unmount();

  stubServer(sample, () => problem(503, 20, 'gateway_unavailable'));
  renderApp(`/servers/${id}`);
  fireEvent.click(await refreshButton());

  await screen.findByText('No se pudo llegar a la pasarela. No se ha cambiado nada.');
  expect(screen.getByText('2 herramientas')).toBeTruthy();
  expect(screen.getByText(lastRead(sample.toolsReadAt))).toBeTruthy();
});
