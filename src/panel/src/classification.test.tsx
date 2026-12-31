import { act, screen } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { classification, openServer, policy, tool } from './test/classification';
import { json, problem } from './test/renderApp';
import { describedText } from './test/servers';

// Historia 2.2: corregir la clasificación de una herramienta en la pantalla Servidor, con el bff simulado.
afterEach(() => {
  vi.useRealTimers();
});

test('AC2b_al_elegir_normal_sale_el_PUT_sin_pulsar_nada_y_la_politica_pasa_a_permitir_Propuesta', async () => {
  const { bff } = await openServer([tool('edit_task')]);

  await classification.choose('edit_task', 2);

  expect(bff.puts.map((p) => [p.toolId, p.setting, p.body])).toEqual([
    ['id-edit_task', 'classification', { classification: 2 }],
  ]);

  await bff.save(bff.puts[0]);

  expect(policy.chosen('edit_task')).toBe('permitir');
  expect(policy.mark('edit_task')).toBe('Propuesta');
});

test('AC3b_con_la_politica_manual_cambiar_la_clasificacion_la_deja_en_bloquear_Manual', async () => {
  const { bff } = await openServer([tool('delete_task', { classification: 3, policy: 2, policySource: 2 })]);

  await classification.choose('delete_task', 2);
  expect(bff.puts).toHaveLength(1);
  await bff.save(bff.puts[0]);

  expect(classification.chosen('delete_task')).toBe('normal');
  expect(policy.chosen('delete_task')).toBe('bloquear');
  expect(policy.mark('delete_task')).toBe('Manual');
});

test('AC5d_un_code_7_12_o_19_devuelve_el_valor_anterior_con_el_error_en_la_celda_de_la_clasificacion', async () => {
  for (const [status, code, codeDesc, text] of [
    [404, 7, 'tool_not_found', 'Esta herramienta ya no existe. Vuelve a leer las herramientas.'],
    [403, 12, 'forbidden', 'No tienes permiso para hacer esto.'],
    [400, 19, 'invalid_request', 'No se pudo guardar: faltan datos o no son válidos.'],
  ] as const) {
    const { bff, unmount } = await openServer([tool('edit_task')]);

    await classification.choose('edit_task', 2);
    bff.puts[0].respond(problem(status, code, codeDesc));
    const message = await screen.findByText(text);

    expect(classification.chosen('edit_task'), codeDesc).toBe('sin anotar');
    expect(policy.chosen('edit_task'), codeDesc).toBe('pedir aprobación');
    expect(policy.mark('edit_task'), codeDesc).toBe('Propuesta');
    const alerted = message.closest('[role="alert"]');
    expect(alerted, `${codeDesc}: el texto no está en un role="alert"`).not.toBeNull();
    expect(classification.cell('edit_task').contains(alerted), codeDesc).toBe(true);
    expect(describedText(classification.control('edit_task')), codeDesc).toContain(text);
    unmount();
  }
});

test('AC6_cada_fila_tiene_Clasificacion_de_su_herramienta_y_Guardado_dura_3_segundos_en_su_celda', async () => {
  const { bff } = await openServer([
    tool('delete_task', { classification: 3 }),
    tool('edit_task'),
    tool('list_tasks', { classification: 1, policy: 1 }),
  ]);

  expect(screen.getAllByRole('combobox', { name: /^Clasificación de / })).toHaveLength(3);
  for (const [name, chosen] of [
    ['delete_task', 'destructiva'],
    ['edit_task', 'sin anotar'],
    ['list_tasks', 'solo lectura'],
  ]) {
    expect(classification.chosen(name), name).toBe(chosen);
    expect(classification.control(name).closest('tr')!.textContent, name).toContain(name);
  }
  // La región existe, vacía, antes de cambiar nada.
  const region = classification.cell('edit_task').querySelector('[role="status"]')!;
  expect(region, 'la celda no tiene región role="status"').not.toBeNull();
  expect(region.textContent).toBe('');

  await classification.choose('edit_task', 2);

  // Desde aquí, reloj simulado: el plazo de «Guardado» se mide sin esperar.
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
  bff.puts[0].respond(
    json(200, { ...tool('edit_task'), classification: 2, classificationSource: 2, policy: 1 }),
  );
  let waited = 0;
  while (region.textContent === '' && waited < 500) {
    await act(() => vi.advanceTimersByTimeAsync(10));
    waited += 10;
  }

  expect(region.isConnected).toBe(true);
  expect(region.textContent?.trim()).toBe('✔ Guardado');
  await act(() => vi.advanceTimersByTimeAsync(2800));
  expect(region.textContent?.trim()).toBe('✔ Guardado');
  await act(() => vi.advanceTimersByTimeAsync(300));
  expect(region.textContent).toBe('');
});

test('AC7_la_celda_pasa_a_Manual_al_guardar_la_clasificacion_y_no_si_el_PUT_falla', async () => {
  for (const works of [true, false]) {
    const { bff, unmount } = await openServer([tool('edit_task')]);
    expect(classification.mark('edit_task')).toBe('');
    expect(policy.mark('edit_task')).toBe('Propuesta');

    await classification.choose('edit_task', 2);
    if (works) {
      await bff.save(bff.puts[0]);
      expect(classification.mark('edit_task')).toBe('Manual');
    } else {
      bff.puts[0].respond(problem(500, 0, 'error'));
      await screen.findByText('No se pudo completar. Inténtalo de nuevo.');
      expect(classification.mark('edit_task')).toBe('');
    }
    expect(policy.mark('edit_task')).toBe('Propuesta');
    unmount();
  }
});
