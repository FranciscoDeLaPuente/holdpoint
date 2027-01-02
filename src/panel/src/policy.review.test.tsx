import { act, fireEvent, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { json, problem, renderApp } from './test/renderApp';
import { choose, chosen, flush, mark, serverId, status, stubPolicyBff, tool } from './test/policy';

// Huecos de pruebas de la revisión de la historia 2.1: concurrencia del guardado de la política en el panel.
const tools = () => [tool('delete_task'), tool('list_tasks', 1)];

/** Abre la pantalla con el bff simulado. */
async function open() {
  const bff = stubPolicyBff(tools());
  const view = renderApp(`/servers/${serverId}`);
  await screen.findByText('delete_task');
  return { bff, ...view };
}

const refreshButton = () => screen.getByRole('button', { name: 'Volver a leer herramientas' });

/** Texto de la opción elegida del selector de clasificación de una herramienta. */
const classification = (name: string) =>
  (screen.getByRole('combobox', { name: `Clasificación de ${name}` }) as HTMLSelectElement).selectedOptions[0]
    .textContent;

/** Cuerpo de una relectura que deja el servidor como se diga. */
const refreshed = (server: unknown) => json(200, { added: [], retired: [], changed: [], server });

test('Revision_la_relectura_no_se_lleva_por_delante_el_GET_que_corrige_un_PUT_fallido', async () => {
  const { bff } = await open();

  await choose('delete_task', 2);
  fireEvent.click(refreshButton());
  await flush();
  // La relectura se calculó antes de guardar.
  const stale = bff.server();
  // El cambio sí se guarda, pero la respuesta del PUT es un 500.
  bff.state.tools = [{ ...bff.state.tools[0], policy: 2, policySource: 2 }, bff.state.tools[1]];
  bff.state.holdGets = true;
  bff.puts[0].respond(problem(500, 0, 'error'));
  await flush();
  expect(bff.heldGets, 'el GET correctivo del PUT fallido').toHaveLength(1);

  // Llega la relectura con el GET correctivo todavía en vuelo.
  bff.refreshes[0].respond(refreshed(stale));
  await flush();
  expect(bff.heldGets, 'hay que volver a pedir el servidor tras la relectura').toHaveLength(2);

  bff.heldGets[1].respond(json(200, bff.server()));
  await flush();
  expect(chosen('delete_task')).toBe('bloquear');
  expect(mark('delete_task')).toBe('Manual');
});

test('Revision_el_plazo_de_un_Guardado_anterior_no_borra_el_cambio_siguiente_en_vuelo', async () => {
  const { bff } = await open();

  await choose('delete_task', 2);
  await bff.save(bff.puts[0]);
  expect(status('delete_task')).toBe('✔ Guardado');

  await choose('delete_task', 1);
  // Más que los 3 segundos del aviso anterior, sin que responda el segundo PUT.
  await act(() => new Promise((resolve) => setTimeout(resolve, 3200)));

  expect(bff.puts).toHaveLength(2);
  expect(chosen('delete_task')).toBe('permitir');
}, 10000);

test('Revision_la_respuesta_del_PUT_no_pisa_la_clasificacion_que_trajo_una_relectura', async () => {
  const { bff } = await open();
  const before = bff.state.tools[0];

  await choose('delete_task', 2);
  fireEvent.click(refreshButton());
  await flush();
  bff.state.tools = [{ ...before, classification: 2 }, bff.state.tools[1]];
  bff.refreshes[0].respond(refreshed(bff.server()));
  await flush();
  expect(classification('delete_task')).toBe('normal');

  // El PUT responde con la herramienta tal como estaba antes de la relectura.
  bff.puts[0].respond(json(200, { ...before, policy: 2, policySource: 2 }));
  await flush();

  expect(chosen('delete_task')).toBe('bloquear');
  expect(mark('delete_task')).toBe('Manual');
  expect(classification('delete_task')).toBe('normal');
});

test('Revision_al_salir_y_volver_el_cambio_nuevo_sigue_esperando_al_PUT_en_vuelo', async () => {
  const { bff, router } = await open();

  await choose('delete_task', 2);
  await act(() => router.navigate('/settings'));
  await act(() => router.navigate(`/servers/${serverId}`));
  await screen.findByText('delete_task');
  await flush();
  await choose('delete_task', 1);

  expect(bff.puts.map((p) => p.body)).toEqual([{ policy: 2 }]);
  await bff.save(bff.puts[0]);
  expect(bff.puts.map((p) => p.body)).toEqual([{ policy: 2 }, { policy: 1 }]);
});

test('Revision_una_relectura_posterior_a_un_guardado_manda_y_no_pide_el_servidor_de_mas', async () => {
  const { bff } = await open();

  await choose('delete_task', 2);
  await bff.save(bff.puts[0]);

  // Otro administrador la cambia y después se vuelve a leer.
  bff.state.tools = [{ ...bff.state.tools[0], policy: 1 }, bff.state.tools[1]];
  const gets = bff.state.gets;
  bff.state.holdGets = true;
  fireEvent.click(refreshButton());
  await flush();
  bff.refreshes[0].respond(refreshed(bff.server()));
  await flush();

  expect(chosen('delete_task')).toBe('permitir');
  expect(mark('delete_task')).toBe('Manual');
  expect(bff.state.gets).toBe(gets);
});
