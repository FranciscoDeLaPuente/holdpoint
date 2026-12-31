import { act, fireEvent, screen, waitFor } from '@testing-library/react';
import { expect, test } from 'vitest';
import { classification, openServer, policy, tool } from './test/classification';
import { flush, serverId } from './test/policy';
import { json, problem } from './test/renderApp';

// Historia 2.2: filas de la matriz de la spec que se ven en el panel.
const saved = '✔ Guardado';
const generic = 'No se pudo completar. Inténtalo de nuevo.';
const tools = () => [tool('edit_task'), tool('list_tasks', { classification: 1, policy: 1 })];
const open = () => openServer(tools());

const refreshButton = () => screen.getByRole('button', { name: 'Volver a leer herramientas' });

/** Cuerpo de una relectura que deja el servidor como se diga. */
const refreshed = (server: unknown, retired: string[] = []) =>
  json(200, { added: [], retired, changed: [], server });

test('Matriz_politica_y_despues_clasificacion_sin_esperar_salen_en_orden_y_queda_la_politica_elegida', async () => {
  for (const firstFails of [false, true]) {
    const scenario = firstFails ? 'falla el primero' : 'los dos van bien';
    const { bff, unmount } = await open();

    await policy.choose('edit_task', 2);
    await classification.choose('edit_task', 2);
    // El de clasificación espera a la respuesta del de política.
    expect(bff.puts.map((p) => p.setting), scenario).toEqual(['policy']);
    expect(policy.chosen('edit_task'), scenario).toBe('bloquear');
    expect(classification.chosen('edit_task'), scenario).toBe('normal');

    if (firstFails) {
      bff.puts[0].respond(problem(500, 0, 'error'));
      await flush();
    } else {
      await bff.save(bff.puts[0]);
    }
    expect(bff.puts.map((p) => p.setting), scenario).toEqual(['policy', 'classification']);
    expect(classification.chosen('edit_task'), scenario).toBe('normal');

    await bff.save(bff.puts[1]);
    expect(classification.chosen('edit_task'), scenario).toBe('normal');
    expect(classification.alert('edit_task'), scenario).toBe('');
    if (firstFails) {
      expect(policy.alert('edit_task'), scenario).toBe(generic);
      expect(policy.chosen('edit_task'), scenario).toBe('permitir');
      expect(policy.mark('edit_task'), scenario).toBe('Propuesta');
    } else {
      expect(policy.alert('edit_task'), scenario).toBe('');
      expect(policy.chosen('edit_task'), scenario).toBe('bloquear');
      expect(policy.mark('edit_task'), scenario).toBe('Manual');
    }
    unmount();
  }
});

test('Matriz_clasificacion_y_despues_politica_sin_esperar_la_recalculada_no_tapa_el_cambio_pendiente', async () => {
  for (const policyFails of [false, true]) {
    const scenario = policyFails ? 'falla el de política' : 'los dos van bien';
    const { bff, unmount } = await open();

    await classification.choose('edit_task', 2);
    await policy.choose('edit_task', 2);
    expect(bff.puts.map((p) => p.setting), scenario).toEqual(['classification']);

    await bff.save(bff.puts[0]);
    expect(bff.puts.map((p) => p.setting), scenario).toEqual(['classification', 'policy']);
    // La política recalculada (permitir) no se ve: hay un cambio pendiente.
    expect(policy.chosen('edit_task'), scenario).toBe('bloquear');
    expect(classification.chosen('edit_task'), scenario).toBe('normal');

    if (policyFails) {
      bff.puts[1].respond(problem(500, 0, 'error'));
      await flush();
      expect(policy.chosen('edit_task'), scenario).toBe('permitir');
      expect(policy.mark('edit_task'), scenario).toBe('Propuesta');
      expect(policy.alert('edit_task'), scenario).toBe(generic);
    } else {
      await bff.save(bff.puts[1]);
      expect(policy.chosen('edit_task'), scenario).toBe('bloquear');
      expect(policy.mark('edit_task'), scenario).toBe('Manual');
    }
    expect(classification.chosen('edit_task'), scenario).toBe('normal');
    expect(classification.alert('edit_task'), scenario).toBe('');
    unmount();
  }
});

test('Matriz_la_clasificacion_dos_veces_muestra_lo_ultimo_elegido_y_Guardado_solo_tras_el_ultimo', async () => {
  for (const lastFails of [false, true]) {
    const scenario = lastFails ? 'falla el último' : 'los dos van bien';
    const { bff, unmount } = await open();

    await classification.choose('edit_task', 2);
    await classification.choose('edit_task', 3);
    expect(classification.chosen('edit_task'), scenario).toBe('destructiva');
    expect(bff.puts.map((p) => p.body), scenario).toEqual([{ classification: 2 }]);

    await bff.save(bff.puts[0]);
    expect(bff.puts.map((p) => p.body), scenario).toEqual([{ classification: 2 }, { classification: 3 }]);
    expect(classification.chosen('edit_task'), scenario).toBe('destructiva');
    expect(classification.status('edit_task'), scenario).toBe('');

    if (lastFails) {
      // Sin GET que lo corrija: lo que se ve sale de lo ya guardado.
      bff.state.holdGets = true;
      bff.puts[1].respond(problem(500, 0, 'error'));
      await flush();
      expect(classification.chosen('edit_task'), scenario).toBe('normal');
      expect(policy.chosen('edit_task'), scenario).toBe('permitir');
      expect(classification.alert('edit_task'), scenario).toBe(generic);
      expect(classification.status('edit_task'), scenario).toBe('');
    } else {
      await bff.save(bff.puts[1]);
      expect(classification.chosen('edit_task'), scenario).toBe('destructiva');
      expect(policy.chosen('edit_task'), scenario).toBe('pedir aprobación');
      expect(classification.status('edit_task'), scenario).toBe(saved);
    }
    unmount();
  }
});

test('Matriz_relectura_con_un_cambio_de_clasificacion_en_vuelo_conserva_lo_guardado_y_vuelve_a_pedir', async () => {
  const { bff } = await open();

  await classification.choose('edit_task', 2);
  fireEvent.click(refreshButton());
  await flush();
  // La relectura se calculó antes de guardar.
  const stale = bff.server();
  await bff.save(bff.puts[0]);
  const gets = bff.state.gets;
  bff.state.holdGets = true;
  bff.refreshes[0].respond(refreshed(stale));
  await flush();

  expect(classification.chosen('edit_task')).toBe('normal');
  expect(classification.mark('edit_task')).toBe('Manual');
  expect(policy.chosen('edit_task')).toBe('permitir');
  expect(bff.state.gets).toBe(gets + 1);
});

test('Matriz_durante_una_relectura_se_guardan_los_dos_ajustes_y_se_conservan_los_dos', async () => {
  const { bff } = await open();

  fireEvent.click(refreshButton());
  await flush();
  // La relectura se calculó antes de guardar.
  const stale = bff.server();
  await classification.choose('edit_task', 2);
  await bff.save(bff.puts[0]);
  await policy.choose('edit_task', 2);
  await bff.save(bff.puts[1]);
  // Sin GET que lo corrija: lo que se ve sale de la relectura y de los guardados.
  bff.state.holdGets = true;
  bff.refreshes[0].respond(refreshed(stale));
  await flush();

  expect(classification.chosen('edit_task')).toBe('normal');
  expect(classification.mark('edit_task')).toBe('Manual');
  expect(policy.chosen('edit_task')).toBe('bloquear');
  expect(policy.mark('edit_task')).toBe('Manual');
});

test('Matriz_la_relectura_termina_antes_que_el_PUT_se_ve_lo_elegido_y_una_retirada_no_vuelve', async () => {
  for (const retired of [false, true]) {
    const { bff, unmount } = await open();
    const all = bff.state.tools;

    await classification.choose('edit_task', 2);
    const put = bff.puts[0];
    fireEvent.click(refreshButton());
    await flush();
    if (retired) bff.state.tools = all.filter((t) => t.name !== 'edit_task');
    bff.refreshes[0].respond(refreshed(bff.server(), retired ? ['edit_task'] : []));
    await flush();

    if (retired) {
      await waitFor(() => expect(screen.queryByText('edit_task')).toBeNull());
      put.respond(json(200, { ...all[0], classification: 2, classificationSource: 2, policy: 1 }));
      await flush();
      expect(screen.queryByText('edit_task')).toBeNull();
      expect(screen.getByText('list_tasks')).toBeTruthy();
    } else {
      expect(classification.chosen('edit_task')).toBe('normal');
      await bff.save(put);
      expect(classification.chosen('edit_task')).toBe('normal');
      expect(classification.mark('edit_task')).toBe('Manual');
      expect(policy.chosen('edit_task')).toBe('permitir');
    }
    unmount();
  }
});

test('Matriz_un_GET_en_vuelo_al_guardar_la_clasificacion_se_descarta_y_se_vuelve_a_pedir', async () => {
  const { bff, router } = await open();
  // Volver a la pantalla con el servidor en caché deja un GET en vuelo.
  bff.state.holdGets = true;
  await act(() => router.navigate('/settings'));
  await act(() => router.navigate(`/servers/${serverId}`));
  await waitFor(() => expect(bff.heldGets).toHaveLength(1));
  const stale = bff.server();

  await classification.choose('edit_task', 2);
  await bff.save(bff.puts[0]);
  expect(bff.heldGets).toHaveLength(2);
  bff.heldGets[0].respond(json(200, stale));
  await flush();

  expect(classification.chosen('edit_task')).toBe('normal');
  expect(classification.mark('edit_task')).toBe('Manual');
  expect(policy.chosen('edit_task')).toBe('permitir');
});

test('Matriz_otro_fallo_vuelve_a_la_clasificacion_anterior_con_el_texto_generico_y_vuelve_a_pedir', async () => {
  for (const failure of ['500', 'red caída', '503']) {
    const { bff, unmount } = await open();

    await classification.choose('edit_task', 2);
    const gets = bff.state.gets;
    bff.state.holdGets = true;
    if (failure === 'red caída') bff.puts[0].fail();
    else bff.puts[0].respond(new Response('', { status: Number(failure) }));
    await flush();

    expect(classification.chosen('edit_task'), failure).toBe('sin anotar');
    expect(policy.chosen('edit_task'), failure).toBe('pedir aprobación');
    expect(policy.mark('edit_task'), failure).toBe('Propuesta');
    expect(classification.alert('edit_task'), failure).toBe(generic);
    expect(bff.state.gets, failure).toBe(gets + 1);
    unmount();
  }
});

test('Matriz_una_sesion_de_otro_rol_al_clasificar_recibe_sin_permiso_y_vuelve_al_valor_anterior', async () => {
  const { bff } = await open();

  await classification.choose('edit_task', 2);
  bff.puts[0].respond(problem(403, 12, 'forbidden'));
  await flush();

  expect(classification.chosen('edit_task')).toBe('sin anotar');
  expect(classification.alert('edit_task')).toBe('No tienes permiso para hacer esto.');
});
