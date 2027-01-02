import { act, screen, within } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { problem, renderApp } from './test/renderApp';
import { describedText } from './test/servers';
import { alert, choose, chosen, mark, row, select, serverId, status, stubPolicyBff, tool } from './test/policy';

// Historia 2.1: cambiar la política de una herramienta en la pantalla Servidor, con el bff simulado.
afterEach(() => {
  vi.useRealTimers();
});

test('AC2_al_cambiar_el_selector_se_guarda_la_marca_pasa_a_Manual_y_Guardado_dura_3_segundos', async () => {
  const bff = stubPolicyBff([tool('delete_task')]);
  renderApp(`/servers/${serverId}`);
  await screen.findByText('delete_task');
  // La región existe, vacía, antes de cambiar nada.
  const region = within(select('delete_task').closest('td')!).getByRole('status');
  expect(region.textContent).toBe('');
  expect(mark('delete_task')).toBe('Propuesta');

  await choose('delete_task', 2);

  expect(bff.puts.map((p) => [p.toolId, p.body])).toEqual([['id-delete_task', { policy: 2 }]]);

  // Desde aquí, reloj simulado: el plazo de «Guardado» se mide sin esperar.
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
  bff.puts[0].respond(
    new Response(JSON.stringify({ ...tool('delete_task'), policy: 2, policySource: 2 }), {
      status: 200,
      headers: { 'Content-Type': 'application/json' },
    }),
  );
  let waited = 0;
  while (region.textContent === '' && waited < 500) {
    await act(() => vi.advanceTimersByTimeAsync(10));
    waited += 10;
  }

  expect(region.isConnected).toBe(true);
  expect(region.textContent?.trim()).toBe('✔ Guardado');
  expect(mark('delete_task')).toBe('Manual');
  expect(chosen('delete_task')).toBe('bloquear');

  await act(() => vi.advanceTimersByTimeAsync(2800));
  expect(region.textContent?.trim()).toBe('✔ Guardado');
  await act(() => vi.advanceTimersByTimeAsync(300));
  expect(region.textContent).toBe('');
});

test('AC3b_un_code_7_devuelve_el_valor_anterior_con_el_error_en_la_celda_y_asociado_al_selector', async () => {
  const bff = stubPolicyBff([tool('delete_task')]);
  renderApp(`/servers/${serverId}`);
  await screen.findByText('delete_task');

  await choose('delete_task', 2);
  bff.puts[0].respond(problem(404, 7, 'tool_not_found'));

  const text = 'Esta herramienta ya no existe. Vuelve a leer las herramientas.';
  const message = await screen.findByText(text);
  expect(chosen('delete_task')).toBe('pedir aprobación');
  expect(mark('delete_task')).toBe('Propuesta');
  const alerted = message.closest('[role="alert"]');
  expect(alerted, 'el texto no está en un role="alert"').not.toBeNull();
  expect(select('delete_task').closest('td')!.contains(alerted)).toBe(true);
  expect(describedText(select('delete_task'))).toContain(text);
});

test('AC5_un_Approver_que_abre_un_servidor_ve_Sin_permiso_y_ningun_selector', async () => {
  stubPolicyBff([tool('delete_task')], [2]);
  renderApp(`/servers/${serverId}`);

  expect(await screen.findByRole('heading', { name: 'Sin permiso' })).toBeTruthy();
  expect(screen.queryAllByRole('combobox')).toHaveLength(0);
});

test('AC6_cada_selector_se_llama_Politica_de_su_herramienta_con_las_tres_opciones_y_la_suya_elegida', async () => {
  stubPolicyBff([tool('delete_task', 3), tool('edit_task', 2, 2), tool('list_tasks', 1)]);
  renderApp(`/servers/${serverId}`);
  await screen.findByRole('table');

  expect(screen.getAllByRole('combobox', { name: /^Política de / })).toHaveLength(3);
  for (const [name, policy] of [
    ['delete_task', 'pedir aprobación'],
    ['edit_task', 'bloquear'],
    ['list_tasks', 'permitir'],
  ]) {
    expect([...select(name).options].map((o) => o.textContent).sort(), name).toEqual(
      ['bloquear', 'pedir aprobación', 'permitir'],
    );
    expect(chosen(name), name).toBe(policy);
    expect(row(name).contains(select(name)), name).toBe(true);
    expect(alert(name) + status(name), name).toBe('');
  }
});
