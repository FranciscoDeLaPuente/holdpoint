import { act, fireEvent, screen } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { classification, openServer, policy, tool } from './test/classification';
import { flush } from './test/policy';
import { json, problem } from './test/renderApp';

// Huecos de pruebas de la revisión de la historia 2.2: la clasificación en la pantalla Servidor, con el bff simulado.
afterEach(() => {
  vi.useRealTimers();
});

const saved = '✔ Guardado';
const generic = 'No se pudo completar. Inténtalo de nuevo.';
const notFound = 'Esta herramienta ya no existe. Vuelve a leer las herramientas.';

const refreshButton = () => screen.getByRole('button', { name: 'Volver a leer herramientas' });

/** Cuerpo de una relectura que deja el servidor como se diga. */
const refreshed = (server: unknown) => json(200, { added: [], retired: [], changed: [], server });

test('Revision_una_relectura_quita_el_error_de_retirada_de_la_clasificacion_y_conserva_el_otro_de_la_politica', async () => {
  const { bff } = await openServer([tool('edit_task')]);

  await policy.choose('edit_task', 2);
  bff.puts[0].respond(problem(500, 0, 'error'));
  await flush();
  await classification.choose('edit_task', 2);
  bff.puts[1].respond(problem(404, 7, 'tool_not_found'));
  await flush();
  expect(classification.alert('edit_task')).toBe(notFound);
  expect(policy.alert('edit_task')).toBe(generic);

  fireEvent.click(refreshButton());
  await flush();
  bff.refreshes[0].respond(refreshed(bff.server()));
  await flush();

  expect(classification.alert('edit_task')).toBe('');
  expect(screen.queryByText(notFound)).toBeNull();
  expect(policy.alert('edit_task')).toBe(generic);
});

test('Revision_cada_selector_tiene_su_propio_plazo_de_Guardado', async () => {
  const { bff } = await openServer([tool('edit_task')]);
  // Reloj simulado desde antes del primer guardado: los dos plazos se miden sin esperar.
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
  const advance = (milliseconds: number) => act(() => vi.advanceTimersByTimeAsync(milliseconds));
  const choose = async (control: HTMLSelectElement, value: number) => {
    fireEvent.change(control, { target: { value: String(value) } });
    await advance(0);
  };
  const classified = { ...tool('edit_task'), classification: 2, classificationSource: 2, policy: 1 };

  await choose(classification.control('edit_task'), 2);
  bff.puts[0].respond(json(200, classified));
  await advance(30);
  expect(classification.status('edit_task')).toBe(saved);

  await advance(1470); // 1,5 s desde que se guardó la clasificación.
  await choose(policy.control('edit_task'), 2);
  expect(classification.status('edit_task')).toBe(saved);
  bff.puts[1].respond(json(200, { ...classified, policy: 2, policySource: 2 }));
  await advance(30);
  expect(classification.status('edit_task')).toBe(saved);
  expect(policy.status('edit_task')).toBe(saved);

  await advance(1600); // 3,13 s: cumplido el de la clasificación, no el de la política.
  expect(classification.status('edit_task')).toBe('');
  expect(policy.status('edit_task')).toBe(saved);

  await advance(1200); // 4,33 s: unos 2,8 s del de la política.
  expect(policy.status('edit_task')).toBe(saved);
  await advance(300); // 4,63 s.
  expect(policy.status('edit_task')).toBe('');
});

test('Revision_la_respuesta_del_PUT_de_clasificacion_no_pisa_el_nombre_ni_la_descripcion_de_una_relectura', async () => {
  const { bff } = await openServer([tool('edit_task')]);
  const before = bff.state.tools[0];

  await classification.choose('edit_task', 2);
  fireEvent.click(refreshButton());
  await flush();
  const read = { ...before, name: 'edit_task_v2', description: 'Descripción nueva.' };
  bff.refreshes[0].respond(refreshed({ ...bff.server(), tools: [read] }));
  await flush();
  expect(screen.getByText('Descripción nueva.')).toBeTruthy();

  // El PUT responde con la herramienta tal como estaba antes de la relectura, y ningún GET lo corrige.
  bff.state.holdGets = true;
  bff.puts[0].respond(json(200, { ...before, classification: 2, classificationSource: 2, policy: 1 }));
  await flush();

  expect(screen.getByText('edit_task_v2')).toBeTruthy();
  expect(screen.queryByText('edit_task')).toBeNull();
  expect(screen.getByText('Descripción nueva.')).toBeTruthy();
  expect(classification.chosen('edit_task_v2')).toBe('normal');
  expect(classification.mark('edit_task_v2')).toBe('Manual');
  expect(policy.chosen('edit_task_v2')).toBe('permitir');
});

test('Revision_durante_una_relectura_se_guarda_la_politica_y_despues_la_clasificacion_y_se_conservan_las_dos', async () => {
  const { bff } = await openServer([tool('edit_task')]);

  fireEvent.click(refreshButton());
  await flush();
  // La relectura se calculó antes de guardar.
  const stale = bff.server();
  await policy.choose('edit_task', 2);
  await bff.save(bff.puts[0]);
  await classification.choose('edit_task', 2);
  await bff.save(bff.puts[1]);
  // Sin GET que lo corrija: lo que se ve sale de la relectura y de los guardados.
  bff.state.holdGets = true;
  bff.refreshes[0].respond(refreshed(stale));
  await flush();

  expect(policy.chosen('edit_task')).toBe('bloquear');
  expect(policy.mark('edit_task')).toBe('Manual');
  expect(classification.chosen('edit_task')).toBe('normal');
  expect(classification.mark('edit_task')).toBe('Manual');
});
