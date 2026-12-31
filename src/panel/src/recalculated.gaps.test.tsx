import { act, fireEvent, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { classification, openServer, policy, tool, type FakeTool } from './test/classification';
import { flush, serverId } from './test/policy';
import { json, problem, renderApp, stubFetch } from './test/renderApp';
import { describedText } from './test/servers';

// Huecos de la segunda revisión de la ampliación de la historia 2.2: los avisos de política recalculada.
const saved = '✔ Guardado';
const generic = 'No se pudo completar. Inténtalo de nuevo.';
const recalculatedAllow = 'Recalculada: permitir';
const announcedAllow = 'Política recalculada: permitir';

/** La región invisible de la pantalla: la única `role="status"` fuera de la tabla. */
function announcer() {
  const regions = screen.getAllByRole('status').filter((region) => !region.closest('table'));
  expect(regions, 'regiones role="status" fuera de la tabla').toHaveLength(1);
  return regions[0];
}

/** Aviso «Recalculada: …» de la celda de la política, o cadena vacía. */
const notice = (name: string) => /Recalculada: .*/.exec(policy.cell(name).textContent!)?.[0] ?? '';

const refreshButton = () => screen.getByRole('button', { name: 'Volver a leer herramientas' });
const closeDialog = async () => {
  fireEvent.click(screen.getByRole('button', { name: 'Cerrar' }));
  await flush();
};

/** Cuerpo de una relectura que deja el servidor como se diga. */
const refreshed = (server: unknown, changed: string[] = []) =>
  json(200, { added: [], retired: [], changed, server });

/** Cambia una herramienta en el servidor simulado, sin que la pantalla lo sepa todavía. */
function store(state: { tools: FakeTool[] }, name: string, changes: Partial<FakeTool>) {
  state.tools = state.tools.map((t) => (t.name === name ? { ...t, ...changes } : t));
}

const otherId = '0198c000-0000-7000-8000-000000000002';
const classified = { classification: 2, classificationSource: 2, policy: 1 };

/** bff simulado con dos servidores, A y B, cada uno con una herramienta sin anotar. */
async function openTwoServers() {
  const toolA = tool('edit_task');
  const toolB = tool('create_task');
  const server = (id: string, name: string, tools: FakeTool[]) => ({
    id,
    name,
    url: 'http://sample-server:8080/mcp',
    hasCredential: true,
    toolsReadAt: '2026-12-30T09:00:00Z',
    tools,
  });
  const a = server(serverId, 'Servidor A', [toolA]);
  const b = server(otherId, 'Servidor B', [toolB]);
  const refreshes: ((response: Response) => void)[] = [];
  const puts: ((response: Response) => void)[] = [];
  stubFetch(({ method, path }) => {
    if (path === '/api/auth/me') return json(200, { username: 'admin', displayName: 'Lucía', roles: [1] });
    if (method === 'GET' && path === `/api/servers/${serverId}`) return json(200, a);
    if (method === 'GET' && path === `/api/servers/${otherId}`) return json(200, b);
    const pending = method === 'POST' ? refreshes : puts;
    return new Promise<Response>((resolve) => pending.push(resolve));
  });
  const { router } = renderApp(`/servers/${serverId}`);
  await screen.findByText('edit_task');

  return {
    /** Pide la relectura de A, que queda en vuelo. */
    async refreshA() {
      fireEvent.click(refreshButton());
      await flush();
    },
    /** Responde la relectura de A, que recalcula la política de su herramienta. */
    async answerRefreshA() {
      const tools = [{ ...toolA, classification: 2, policy: 1 }];
      refreshes[0](refreshed({ ...a, tools }, ['edit_task']));
      await flush();
    },
    /** Pasa a B sin desmontar la pantalla. */
    async goToB() {
      await act(() => router.navigate(`/servers/${otherId}`));
      await screen.findByText('create_task');
      await flush();
    },
    /** Guarda en B una clasificación que recalcula la política. */
    async classifyInB() {
      await classification.choose('create_task', 2);
      puts[0](json(200, { ...toolB, ...classified }));
      await flush();
    },
  };
}

test('Revision_la_relectura_de_otro_servidor_no_deja_mudos_los_avisos_del_que_esta_en_pantalla', async () => {
  const app = await openTwoServers();

  await app.refreshA();
  await app.goToB();
  await app.answerRefreshA();
  await app.classifyInB();

  expect(notice('create_task')).toBe(recalculatedAllow);
  expect(announcer().textContent).toBe(announcedAllow);
});

test('Revision_la_relectura_de_otro_servidor_no_quita_un_aviso_que_ya_habia', async () => {
  const app = await openTwoServers();

  await app.refreshA();
  await app.goToB();
  await app.classifyInB();
  expect(notice('create_task')).toBe(recalculatedAllow);
  await app.answerRefreshA();

  expect(notice('create_task')).toBe(recalculatedAllow);
});

test('Revision_saltar_a_otro_servidor_con_el_dialogo_abierto_no_deja_mudos_sus_avisos', async () => {
  const app = await openTwoServers();

  await app.refreshA();
  await app.answerRefreshA();
  expect(screen.getByRole('button', { name: 'Cerrar' })).toBeTruthy();
  await app.goToB();
  expect(screen.queryByRole('button', { name: 'Cerrar' })).toBeNull();
  await app.classifyInB();

  expect(notice('create_task')).toBe(recalculatedAllow);
  expect(announcer().textContent).toBe(announcedAllow);
});

test('Revision_una_relectura_con_500_que_si_se_aplico_avisa_al_llegar_el_GET', async () => {
  const { bff } = await openServer([tool('edit_task'), tool('create_task')]);
  const region = announcer();

  fireEvent.click(refreshButton());
  await flush();
  // La relectura se aplica (y otro administrador corrige a mano la segunda), pero la respuesta es un 500.
  store(bff.state, 'edit_task', { classification: 2, policy: 1 });
  store(bff.state, 'create_task', classified);
  const gets = bff.state.gets;
  bff.refreshes[0].respond(problem(500, 0, 'error'));
  await flush();
  await flush();

  expect(bff.state.gets).toBe(gets + 1);
  expect(policy.chosen('edit_task')).toBe('permitir');
  expect(policy.chosen('create_task')).toBe('permitir');
  expect(screen.queryByRole('button', { name: 'Cerrar' })).toBeNull();
  expect(notice('edit_task')).toBe(recalculatedAllow);
  expect(notice('create_task')).toBe('');
  expect(region.textContent).toBe(announcedAllow);
});

test('Revision_el_aviso_y_el_error_estan_en_la_descripcion_accesible_del_selector_de_politica', async () => {
  const { bff } = await openServer([tool('edit_task'), tool('create_task')]);

  await classification.choose('create_task', 2);
  await bff.save(bff.puts[0]);
  expect(notice('create_task')).toBe(recalculatedAllow);
  expect(describedText(policy.control('create_task'))).toContain(recalculatedAllow);

  // Con error además del aviso: falla el cambio de política pendiente mientras se recalculaba.
  await classification.choose('edit_task', 2);
  await policy.choose('edit_task', 2);
  await bff.save(bff.puts[1]);
  bff.puts[2].respond(problem(500, 0, 'error'));
  await flush();
  expect(policy.alert('edit_task')).toBe(generic);
  expect(notice('edit_task')).toBe(recalculatedAllow);
  expect(describedText(policy.control('edit_task'))).toContain(generic);
  expect(describedText(policy.control('edit_task'))).toContain(recalculatedAllow);
});

test('Revision_una_segunda_respuesta_con_la_misma_politica_no_vuelve_a_anunciarla', async () => {
  const { bff } = await openServer([tool('edit_task')]);
  const region = announcer();

  await classification.choose('edit_task', 2);
  await classification.choose('edit_task', 1);
  await bff.save(bff.puts[0]);
  expect(region.textContent).toBe(announcedAllow);
  const text = region.firstChild;

  await bff.save(bff.puts[1]);

  expect(classification.status('edit_task')).toBe(saved);
  expect(region.textContent).toBe(announcedAllow);
  expect(region.firstChild === text, 'se ha vuelto a anunciar').toBe(true);
});

test('Revision_el_siguiente_cambio_en_la_herramienta_vacia_la_region', async () => {
  for (const next of ['clasificación', 'política'] as const) {
    const { bff, unmount } = await openServer([tool('edit_task')]);
    const region = announcer();
    await classification.choose('edit_task', 2);
    await bff.save(bff.puts[0]);
    expect(region.textContent, next).toBe(announcedAllow);

    if (next === 'clasificación') await classification.choose('edit_task', 3);
    else await policy.choose('edit_task', 2);

    expect(region.textContent, next).toBe('');
    unmount();
  }
});

test('Revision_una_relectura_sin_cambios_quita_el_aviso_y_vacia_la_region', async () => {
  const { bff } = await openServer([tool('edit_task')]);
  const region = announcer();
  await classification.choose('edit_task', 2);
  await bff.save(bff.puts[0]);
  expect(notice('edit_task')).toBe(recalculatedAllow);
  expect(region.textContent).toBe(announcedAllow);

  fireEvent.click(refreshButton());
  await flush();
  bff.refreshes[0].respond(refreshed(bff.server()));
  await flush();

  expect(notice('edit_task')).toBe('');
  expect(region.textContent).toBe('');
  await closeDialog();
  expect(notice('edit_task')).toBe('');
  expect(region.textContent).toBe('');
});

test('Revision_una_politica_cambiada_por_otro_administrador_en_una_relectura_sin_cambios_no_se_avisa', async () => {
  const { bff } = await openServer([tool('edit_task')]);
  const region = announcer();

  fireEvent.click(refreshButton());
  await flush();
  store(bff.state, 'edit_task', classified);
  bff.refreshes[0].respond(refreshed(bff.server()));
  await flush();

  expect(policy.chosen('edit_task')).toBe('permitir');
  expect(notice('edit_task')).toBe('');
  await closeDialog();
  expect(notice('edit_task')).toBe('');
  expect(region.textContent).toBe('');
});

test('Revision_un_GET_con_otra_politica_propuesta_quita_el_aviso_y_no_pone_otro', async () => {
  const { bff } = await openServer([tool('edit_task'), tool('list_tasks')]);
  const region = announcer();
  await classification.choose('edit_task', 2);
  await bff.save(bff.puts[0]);
  expect(notice('edit_task')).toBe(recalculatedAllow);

  // Otro administrador la clasifica como destructiva; el fallo de otra herramienta hace que se vuelva a pedir.
  store(bff.state, 'edit_task', { classification: 3, policy: 3 });
  await policy.choose('list_tasks', 2);
  bff.puts[1].respond(problem(500, 0, 'error'));
  await flush();

  expect(policy.chosen('edit_task')).toBe('pedir aprobación');
  expect(notice('edit_task')).toBe('');
  expect(region.textContent).toBe('');
});

test('Revision_un_cambio_de_politica_que_no_se_guardo_no_pasa_por_Guardado_al_recalcularse_a_ese_valor', async () => {
  const { bff } = await openServer([tool('edit_task')]);

  await policy.choose('edit_task', 1);
  bff.puts[0].respond(problem(500, 0, 'error'));
  await flush();
  expect(policy.alert('edit_task')).toBe(generic);

  await classification.choose('edit_task', 2);
  await bff.save(bff.puts[1]);
  await flush();

  expect(policy.chosen('edit_task')).toBe('permitir');
  expect(policy.status('edit_task')).toBe('');
  expect(policy.mark('edit_task')).toBe('Propuesta');
});

test('Revision_dos_herramientas_recalculadas_seguidas_a_la_misma_politica_se_anuncian_las_dos', async () => {
  const { bff } = await openServer([tool('edit_task'), tool('create_task')]);
  const region = announcer();

  // Los dos envíos salen antes de la primera respuesta: entre los dos anuncios no se vacía la región.
  await classification.choose('edit_task', 2);
  await classification.choose('create_task', 2);
  await bff.save(bff.puts[0]);
  expect(region.textContent).toBe(announcedAllow);
  const text = region.firstChild;

  await bff.save(bff.puts[1]);

  expect(region.textContent).toBe(announcedAllow);
  expect(region.firstChild === text, 'no se ha vuelto a anunciar').toBe(false);
});
