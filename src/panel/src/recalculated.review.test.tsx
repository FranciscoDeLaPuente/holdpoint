import { fireEvent, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { classification, openServer, policy, tool, type FakeTool } from './test/classification';
import { flush } from './test/policy';
import { json, problem } from './test/renderApp';

// Huecos de la revisión de la ampliación de la historia 2.2: el aviso de recálculo cuando un GET trae el valor nuevo
// antes que la respuesta del envío que lo provoca.
const saved = '✔ Guardado';
const announcedAllow = 'Política recalculada: permitir';
const recalculatedAllow = 'Recalculada: permitir';

/** La región invisible de la pantalla: la única `role="status"` fuera de la tabla. */
function announcer() {
  const regions = screen.getAllByRole('status').filter((region) => !region.closest('table'));
  expect(regions, 'regiones role="status" fuera de la tabla').toHaveLength(1);
  return regions[0];
}

/** Aviso «Recalculada: …» de la celda de la política, o cadena vacía. */
const notice = (name: string) => /Recalculada: .*/.exec(policy.cell(name).textContent!)?.[0] ?? '';

/** «edit_task» sin anotar y otra herramienta, cuyo fallo sirve para que se vuelva a pedir el servidor. */
const open = () => openServer([tool('edit_task'), tool('list_tasks')]);

/** Deja `edit_task` como diga `changes` en el servidor, sin que la pantalla lo sepa todavía. */
function store(state: { tools: FakeTool[] }, changes: Partial<FakeTool>) {
  state.tools = state.tools.map((t) => (t.name === 'edit_task' ? { ...t, ...changes } : t));
}

const classified = { classification: 2, classificationSource: 2, policy: 1 };

/** Un cambio de otra herramienta falla con un 500: el panel vuelve a pedir el servidor sin salir de la pantalla. */
async function reloadThroughAnotherFailure(bff: Awaited<ReturnType<typeof open>>['bff']) {
  const gets = bff.state.gets;
  await policy.choose('list_tasks', 2);
  bff.puts.at(-1)!.respond(problem(500, 0, 'error'));
  await flush();
  expect(bff.state.gets, 'no se ha vuelto a pedir el servidor').toBe(gets + 1);
  expect(policy.chosen('edit_task'), 'el GET no ha traído la política nueva').toBe('permitir');
}

test('Revision_si_un_GET_trae_la_politica_antes_que_la_respuesta_del_PUT_se_avisa_igual', async () => {
  const { bff } = await open();
  const region = announcer();

  await classification.choose('edit_task', 2);
  store(bff.state, classified);
  await reloadThroughAnotherFailure(bff);

  bff.puts[0].respond(json(200, bff.state.tools[0]));
  await flush();

  expect(classification.status('edit_task')).toBe(saved);
  expect(notice('edit_task')).toBe(recalculatedAllow);
  expect(region.textContent).toBe(announcedAllow);
});

test('Revision_si_un_GET_trae_la_politica_antes_del_500_de_un_PUT_que_si_se_guardo_se_avisa_igual', async () => {
  const { bff } = await open();
  const region = announcer();

  await classification.choose('edit_task', 2);
  store(bff.state, classified);
  await reloadThroughAnotherFailure(bff);

  const gets = bff.state.gets;
  bff.puts[0].respond(problem(500, 0, 'error'));
  await flush();
  await flush();

  expect(bff.state.gets).toBe(gets + 1);
  expect(classification.alert('edit_task')).toBe('');
  expect(classification.status('edit_task')).toBe(saved);
  expect(notice('edit_task')).toBe(recalculatedAllow);
  expect(region.textContent).toBe(announcedAllow);
});

test('Revision_si_un_GET_trae_la_politica_antes_que_la_relectura_se_avisa_igual', async () => {
  const { bff } = await open();
  const region = announcer();

  fireEvent.click(screen.getByRole('button', { name: 'Volver a leer herramientas' }));
  await flush();
  // Las anotaciones cambian: la relectura ya lo ha escrito, pero todavía no ha respondido.
  store(bff.state, { classification: 2, policy: 1 });
  await reloadThroughAnotherFailure(bff);

  bff.refreshes[0].respond(json(200, { added: [], retired: [], changed: ['edit_task'], server: bff.server() }));
  await flush();
  expect(notice('edit_task')).toBe(recalculatedAllow);

  fireEvent.click(screen.getByRole('button', { name: 'Cerrar' }));
  await flush();
  expect(region.textContent).toBe(announcedAllow);
});

test('Revision_dos_clasificaciones_seguidas_acaban_avisando_de_la_politica_que_queda', async () => {
  const { bff } = await open();
  const region = announcer();

  await classification.choose('edit_task', 2);
  await classification.choose('edit_task', 3);
  await bff.save(bff.puts[0]);
  await bff.save(bff.puts[1]);

  expect(policy.chosen('edit_task')).toBe('pedir aprobación');
  expect(notice('edit_task')).toBe('Recalculada: pedir aprobación');
  expect(region.textContent).toBe('Política recalculada: pedir aprobación');
});
