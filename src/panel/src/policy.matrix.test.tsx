import { act, fireEvent, screen, waitFor } from '@testing-library/react';
import { expect, test } from 'vitest';
import { json, problem, renderApp } from './test/renderApp';
import { alert, choose, chosen, flush, mark, select, serverId, status, stubPolicyBff, tool } from './test/policy';

// Historia 2.1: filas de la matriz de la spec que se ven en el panel.
const saved = '✔ Guardado';
const notFound = 'Esta herramienta ya no existe. Vuelve a leer las herramientas.';
const generic = 'No se pudo completar. Inténtalo de nuevo.';
const tools = () => [tool('delete_task'), tool('list_tasks', 1)];

/** Abre la pantalla con el bff simulado. */
async function open() {
  const bff = stubPolicyBff(tools());
  const view = renderApp(`/servers/${serverId}`);
  await screen.findByText('delete_task');
  return { bff, ...view };
}

const refreshButton = () => screen.getByRole('button', { name: 'Volver a leer herramientas' });

/** Cuerpo de una relectura que deja el servidor como se diga. */
const refreshed = (server: unknown, retired: string[] = []) =>
  json(200, { added: [], retired, changed: [], server });

test('Matriz_dos_selectores_seguidos_cada_uno_conserva_su_valor_y_muestra_su_resultado', async () => {
  const { bff } = await open();

  await choose('delete_task', 2);
  await choose('list_tasks', 3);
  // En paralelo: los dos PUT salen sin esperarse.
  expect(bff.puts.map((p) => p.toolId)).toEqual(['id-delete_task', 'id-list_tasks']);
  expect([chosen('delete_task'), chosen('list_tasks')]).toEqual(['bloquear', 'pedir aprobación']);

  // Responde antes el segundo.
  await bff.save(bff.puts[1]);
  expect(status('list_tasks')).toBe(saved);
  expect(mark('list_tasks')).toBe('Manual');
  expect(chosen('delete_task')).toBe('bloquear');
  expect(status('delete_task')).toBe('');

  bff.puts[0].respond(problem(500, 0, 'error'));
  await flush();
  expect(chosen('delete_task')).toBe('pedir aprobación');
  expect(alert('delete_task')).toBe(generic);
  expect(chosen('list_tasks')).toBe('pedir aprobación');
  expect(status('list_tasks')).toBe(saved);
  expect(alert('list_tasks')).toBe('');
});

test('Matriz_el_mismo_selector_dos_veces_envia_en_orden_y_se_ve_siempre_lo_ultimo_elegido', async () => {
  for (const scenario of ['las dos van bien', 'falla la primera', 'falla la última']) {
    const { bff, unmount } = await open();

    await choose('delete_task', 2);
    await choose('delete_task', 1);
    expect(chosen('delete_task'), scenario).toBe('permitir');
    expect(bff.puts.map((p) => p.body), scenario).toEqual([{ policy: 2 }]);
    expect(select('delete_task').disabled, scenario).toBe(false);

    if (scenario === 'falla la primera') {
      bff.puts[0].respond(problem(500, 0, 'error'));
      await flush();
    } else {
      await bff.save(bff.puts[0]);
    }
    expect(bff.puts.map((p) => p.body), scenario).toEqual([{ policy: 2 }, { policy: 1 }]);
    expect(chosen('delete_task'), scenario).toBe('permitir');
    expect(status('delete_task'), scenario).toBe('');
    expect(alert('delete_task'), scenario).toBe('');

    if (scenario === 'falla la última') {
      bff.puts[1].respond(problem(500, 0, 'error'));
      await flush();
      expect(chosen('delete_task'), scenario).toBe('bloquear');
      expect(mark('delete_task'), scenario).toBe('Manual');
      expect(alert('delete_task'), scenario).toBe(generic);
      expect(status('delete_task'), scenario).toBe('');
    } else {
      await bff.save(bff.puts[1]);
      expect(chosen('delete_task'), scenario).toBe('permitir');
      expect(mark('delete_task'), scenario).toBe('Manual');
      expect(status('delete_task'), scenario).toBe(saved);
      expect(alert('delete_task'), scenario).toBe('');
    }
    unmount();
  }
});

test('Matriz_relectura_con_un_cambio_en_vuelo_no_pisa_la_politica_guardada_y_vuelve_a_pedir', async () => {
  const { bff } = await open();

  await choose('delete_task', 2);
  fireEvent.click(refreshButton());
  await flush();
  // Las dos siguen en vuelo y el selector no se desactiva.
  expect(bff.puts).toHaveLength(1);
  expect(bff.refreshes).toHaveLength(1);
  expect(select('delete_task').disabled).toBe(false);

  // La relectura se calculó antes de guardar.
  const stale = bff.server();
  await bff.save(bff.puts[0]);
  const gets = bff.state.gets;
  bff.state.holdGets = true;
  bff.refreshes[0].respond(refreshed(stale));
  await flush();

  expect(chosen('delete_task')).toBe('bloquear');
  expect(mark('delete_task')).toBe('Manual');
  expect(bff.state.gets).toBe(gets + 1);
  bff.heldGets[0].respond(json(200, bff.server()));
  await flush();
  expect(chosen('delete_task')).toBe('bloquear');
  expect(mark('delete_task')).toBe('Manual');
});

test('Matriz_si_la_relectura_retira_la_herramienta_en_vuelo_la_respuesta_del_PUT_no_la_recupera', async () => {
  const { bff } = await open();

  await choose('delete_task', 2);
  const put = bff.puts[0];
  fireEvent.click(refreshButton());
  await flush();
  const before = bff.state.tools;
  bff.state.tools = before.filter((t) => t.name !== 'delete_task');
  bff.refreshes[0].respond(refreshed(bff.server(), ['delete_task']));
  await waitFor(() => expect(screen.queryByText('delete_task')).toBeNull());

  put.respond(json(200, { ...before[0], policy: 2, policySource: 2 }));
  await flush();

  expect(screen.queryByText('delete_task')).toBeNull();
  expect(screen.getByText('list_tasks')).toBeTruthy();
});

test('Matriz_un_GET_en_vuelo_al_guardar_se_descarta_y_se_vuelve_a_pedir', async () => {
  const { bff, router } = await open();
  // Volver a la pantalla con el servidor en caché deja un GET en vuelo.
  bff.state.holdGets = true;
  await act(() => router.navigate('/settings'));
  await act(() => router.navigate(`/servers/${serverId}`));
  await waitFor(() => expect(bff.heldGets).toHaveLength(1));
  const stale = bff.server();

  await choose('delete_task', 2);
  await bff.save(bff.puts[0]);
  expect(bff.heldGets).toHaveLength(2);
  bff.heldGets[0].respond(json(200, stale));
  await flush();

  expect(chosen('delete_task')).toBe('bloquear');
  expect(mark('delete_task')).toBe('Manual');
  bff.heldGets[1].respond(json(200, bff.server()));
  await flush();
  expect(chosen('delete_task')).toBe('bloquear');
});

test('Matriz_una_herramienta_retirada_sigue_con_su_error_hasta_releer_y_si_sigue_ahi_se_quita', async () => {
  for (const stillThere of [true, false]) {
    const { bff, unmount } = await open();
    const all = bff.state.tools;

    await choose('delete_task', 2);
    // En el servidor ya no está: un GET que saliera solo quitaría la fila.
    bff.state.tools = all.filter((t) => t.name !== 'delete_task');
    bff.puts[0].respond(problem(404, 7, 'tool_not_found'));
    await flush();
    expect(screen.getByText('delete_task')).toBeTruthy();
    expect(alert('delete_task')).toBe(notFound);

    fireEvent.click(refreshButton());
    await flush();
    if (stillThere) bff.state.tools = all;
    bff.refreshes[0].respond(refreshed(bff.server(), stillThere ? [] : ['delete_task']));
    await flush();

    if (stillThere) {
      expect(alert('delete_task')).toBe('');
      expect(screen.queryByText(notFound)).toBeNull();
    } else {
      expect(screen.queryByText('delete_task')).toBeNull();
    }
    unmount();
  }
});

test('Matriz_otro_fallo_vuelve_al_valor_anterior_con_el_texto_generico_y_vuelve_a_pedir', async () => {
  for (const failure of ['500', 'red caída', '503']) {
    const { bff, unmount } = await open();

    await choose('delete_task', 2);
    const gets = bff.state.gets;
    bff.state.holdGets = true;
    if (failure === 'red caída') bff.puts[0].fail();
    else bff.puts[0].respond(new Response('', { status: Number(failure) }));
    await flush();

    expect(chosen('delete_task'), failure).toBe('pedir aprobación');
    expect(mark('delete_task'), failure).toBe('Propuesta');
    expect(alert('delete_task'), failure).toBe(generic);
    expect(bff.state.gets, failure).toBe(gets + 1);

    // Sí llegó a guardarse: lo dice el servidor al volver a pedirlo.
    bff.state.tools = [{ ...bff.state.tools[0], policy: 2, policySource: 2 }, bff.state.tools[1]];
    bff.heldGets[0].respond(json(200, bff.server()));
    await flush();
    expect(chosen('delete_task'), failure).toBe('bloquear');
    expect(mark('delete_task'), failure).toBe('Manual');
    unmount();
  }
});

test('Matriz_una_sesion_de_otro_rol_recibe_el_texto_de_sin_permiso_y_vuelve_al_valor_anterior', async () => {
  const { bff } = await open();

  await choose('delete_task', 2);
  bff.puts[0].respond(problem(403, 12, 'forbidden'));
  await flush();

  expect(chosen('delete_task')).toBe('pedir aprobación');
  expect(mark('delete_task')).toBe('Propuesta');
  expect(alert('delete_task')).toBe('No tienes permiso para hacer esto.');
});

test('Matriz_un_cambio_nuevo_quita_el_aviso_anterior', async () => {
  const { bff } = await open();

  await choose('delete_task', 2);
  await bff.save(bff.puts[0]);
  expect(status('delete_task')).toBe(saved);

  await choose('delete_task', 1);
  expect(status('delete_task')).toBe('');

  bff.puts[1].respond(problem(500, 0, 'error'));
  await flush();
  expect(alert('delete_task')).toBe(generic);

  await choose('delete_task', 3);
  expect(alert('delete_task')).toBe('');
  expect(screen.queryByText(generic)).toBeNull();
});
