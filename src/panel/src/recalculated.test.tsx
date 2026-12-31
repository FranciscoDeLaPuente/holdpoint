import { act, fireEvent, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { classification, openServer, policy, tool, type FakeTool } from './test/classification';
import { flush } from './test/policy';
import { json, problem } from './test/renderApp';

// Historia 2.2, ampliación: avisos de política recalculada, el error ligado a la política activa y el guardado que
// da error y sí se hizo.
const saved = '✔ Guardado';
const generic = 'No se pudo completar. Inténtalo de nuevo.';

/** La región invisible de la pantalla: la única `role="status"` fuera de la tabla. */
function announcer() {
  const regions = screen.getAllByRole('status').filter((region) => !region.closest('table'));
  expect(regions, 'regiones role="status" fuera de la tabla').toHaveLength(1);
  return regions[0];
}

/** Aviso «Recalculada: …» de la celda de la política, o cadena vacía. */
const notice = (name: string) => /Recalculada: .*/.exec(policy.cell(name).textContent!)?.[0] ?? '';

/** Deja pasar más que los 3 segundos de «✔ Guardado». */
const pastSaved = () => act(() => new Promise((resolve) => setTimeout(resolve, 3200)));

test('AC9_al_recalcularse_se_ve_Recalculada_se_anuncia_y_dura_hasta_el_siguiente_cambio', async () => {
  for (const next of ['clasificación', 'política'] as const) {
    const { bff, unmount } = await openServer([tool('edit_task')]);
    const region = announcer();
    expect(region.textContent).toBe('');

    await classification.choose('edit_task', 2);
    await bff.save(bff.puts[0]);

    expect(notice('edit_task'), next).toBe('Recalculada: permitir');
    expect(region.isConnected, next).toBe(true);
    expect(region.textContent, next).toBe('Política recalculada: permitir');
    if (next === 'clasificación') {
      await pastSaved();
      expect(classification.status('edit_task')).toBe('');
      expect(notice('edit_task')).toBe('Recalculada: permitir');
      await classification.choose('edit_task', 3);
    } else {
      await policy.choose('edit_task', 2);
    }
    expect(notice('edit_task'), next).toBe('');
    unmount();
  }
}, 10000);

test('AC10_con_politica_Manual_o_con_la_misma_propuesta_no_sale_ningun_aviso', async () => {
  const { bff } = await openServer([
    tool('delete_task', { classification: 3, policy: 2, policySource: 2 }),
    tool('edit_task'),
  ]);
  const region = announcer();
  expect(region.textContent).toBe('');

  // La primera tiene política manual; en la segunda, «destructiva» propone lo mismo que «sin anotar».
  for (const [index, name, value] of [
    [0, 'delete_task', 2],
    [1, 'edit_task', 3],
  ] as const) {
    await classification.choose(name, value);
    await bff.save(bff.puts[index]);

    expect(classification.status(name), name).toBe(saved);
    expect(notice(name), name).toBe('');
    expect(region.textContent, name).toBe('');
  }
});

test('AC11_el_error_de_la_politica_desaparece_solo_si_cambia_la_politica_activa', async () => {
  for (const [value, changes] of [
    [2, true],
    [3, false],
  ] as const) {
    const scenario = changes ? 'la política cambia' : 'la política no cambia';
    const { bff, unmount } = await openServer([tool('edit_task')]);
    await policy.choose('edit_task', 2);
    bff.puts[0].respond(problem(500, 0, 'error'));
    await flush();
    expect(policy.alert('edit_task'), scenario).toBe(generic);
    expect(policy.control('edit_task').getAttribute('aria-invalid'), scenario).toBe('true');

    await classification.choose('edit_task', value);
    await bff.save(bff.puts[1]);

    expect(classification.status('edit_task'), scenario).toBe(saved);
    expect(policy.alert('edit_task'), scenario).toBe(changes ? '' : generic);
    expect(policy.control('edit_task').getAttribute('aria-invalid') === 'true', scenario).toBe(!changes);
    expect(notice('edit_task'), scenario).toBe(changes ? 'Recalculada: permitir' : '');
    unmount();
  }
});

test('AC12_un_500_que_si_se_guardo_quita_el_error_y_muestra_Guardado_en_su_selector', async () => {
  const cases: [string, typeof policy, number, Partial<FakeTool>, string][] = [
    ['política', policy, 2, { policy: 2, policySource: 2 }, ''],
    [
      'clasificación',
      classification,
      2,
      { classification: 2, classificationSource: 2, policy: 1 },
      'Recalculada: permitir',
    ],
  ];
  for (const [scenario, selector, value, stored, recalculated] of cases) {
    const { bff, unmount } = await openServer([tool('edit_task')]);
    const region = announcer();

    await selector.choose('edit_task', value);
    const chosen = selector.chosen('edit_task');
    // Sí se guarda, pero la respuesta es un 500: lo dice el servidor al volver a pedirlo.
    bff.state.tools = [{ ...bff.state.tools[0], ...stored }];
    bff.puts[0].respond(problem(500, 0, 'error'));
    await flush();
    await flush();

    expect(selector.chosen('edit_task'), scenario).toBe(chosen);
    expect(selector.alert('edit_task'), scenario).toBe('');
    expect(screen.queryByText(generic), scenario).toBeNull();
    expect(selector.status('edit_task'), scenario).toBe(saved);
    expect(notice('edit_task'), scenario).toBe(recalculated);
    expect(region.textContent, scenario).toBe(recalculated && 'Política recalculada: permitir');
    await pastSaved();
    expect(selector.status('edit_task'), scenario).toBe('');
    unmount();
  }
}, 15000);

test('AC13_tras_una_relectura_se_marcan_las_filas_recalculadas_y_al_cerrar_el_dialogo_se_anuncian', async () => {
  for (const [recalculated, announced] of [
    [['edit_task'], 'Política recalculada: permitir'],
    [['edit_task', 'create_task'], '2 políticas recalculadas. Están marcadas en la tabla.'],
  ] as const) {
    const manual = tool('delete_task', { classification: 3, policy: 2, policySource: 2 });
    const { bff, unmount } = await openServer([...recalculated.map((name) => tool(name)), manual]);
    const region = announcer();
    expect(region.textContent).toBe('');

    fireEvent.click(screen.getByRole('button', { name: 'Volver a leer herramientas' }));
    await flush();
    // Las anotaciones cambian: las propuestas pasan a «permitir»; la manual no se mueve.
    bff.state.tools = bff.state.tools.map((t) =>
      t.id === manual.id ? { ...t, classification: 1 } : { ...t, classification: 2, policy: 1 },
    );
    const changed = bff.state.tools.map((t) => t.name);
    bff.refreshes[0].respond(json(200, { added: [], retired: [], changed, server: bff.server() }));
    await flush();

    for (const name of recalculated) expect(notice(name), name).toBe('Recalculada: permitir');
    expect(notice('delete_task')).toBe('');
    // Con el diálogo modal delante no se anunciaría.
    expect(region.textContent, announced).toBe('');

    fireEvent.click(screen.getByRole('button', { name: 'Cerrar' }));
    await flush();
    expect(region.isConnected).toBe(true);
    expect(region.textContent).toBe(announced);
    unmount();
  }
});

test('Matriz_con_un_cambio_de_politica_pendiente_el_recalculo_no_se_avisa_hasta_que_falla', async () => {
  const { bff } = await openServer([tool('edit_task')]);
  const region = announcer();

  await classification.choose('edit_task', 2);
  await policy.choose('edit_task', 2);
  await bff.save(bff.puts[0]);

  expect(bff.puts).toHaveLength(2);
  expect(policy.chosen('edit_task')).toBe('bloquear');
  expect(notice('edit_task')).toBe('');
  expect(region.textContent).toBe('');

  bff.puts[1].respond(problem(500, 0, 'error'));
  await flush();

  expect(policy.chosen('edit_task')).toBe('permitir');
  expect(policy.alert('edit_task')).toBe(generic);
  expect(notice('edit_task')).toBe('Recalculada: permitir');
  expect(region.textContent).toBe('Política recalculada: permitir');
});
