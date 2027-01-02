import { fireEvent, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { classification, openServer, policy, tool, type FakeTool } from './test/classification';
import { flush } from './test/policy';
import { json } from './test/renderApp';

// Hueco de la revisión de la épica 2: una relectura quita los avisos que ya había al pulsarla y conserva los de los
// ajustes que el usuario cambió mientras leía.
const recalculatedAllow = 'Recalculada: permitir';
const announcedAllow = 'Política recalculada: permitir';

/** La región invisible de la pantalla: la única `role="status"` fuera de la tabla. */
function announcer() {
  const regions = screen.getAllByRole('status').filter((region) => !region.closest('table'));
  expect(regions, 'regiones role="status" fuera de la tabla').toHaveLength(1);
  return regions[0];
}

/** Lo que se escribe en la región desde ahora: cada texto nuevo es un anuncio, aunque repita el anterior. */
function announcements(region: HTMLElement) {
  const texts: string[] = [];
  new MutationObserver((records) => {
    for (const record of records) {
      const added = record.type === 'characterData' ? [record.target] : [...record.addedNodes];
      for (const node of added) if (node.textContent) texts.push(node.textContent);
    }
  }).observe(region, { childList: true, characterData: true, subtree: true });
  return texts;
}

/** Aviso «Recalculada: …» de la celda de la política, o cadena vacía. */
const notice = (name: string) => /Recalculada: .*/.exec(policy.cell(name).textContent!)?.[0] ?? '';

type Bff = Awaited<ReturnType<typeof openServer>>['bff'];

/** Pulsa «Volver a leer herramientas» y devuelve el servidor como lo habrá leído: antes de lo que se guarde después. */
async function startReread(bff: Bff) {
  fireEvent.click(screen.getByRole('button', { name: 'Volver a leer herramientas' }));
  await flush();
  return bff.server();
}

/** Responde la relectura en vuelo. */
async function finishReread(bff: Bff, server: ReturnType<Bff['server']>, changed: FakeTool[] = []) {
  const apply = (list: FakeTool[]) => list.map((t) => changed.find((other) => other.id === t.id) ?? t);
  const tools = apply(server.tools);
  // Lo que ha cambiado la relectura también lo trae el `GET` siguiente.
  bff.state.tools = apply(bff.state.tools);
  const names = changed.map((t) => t.name);
  bff.refreshes[0].respond(json(200, { added: [], retired: [], changed: names, server: { ...server, tools } }));
  await flush();
}

const closeDialog = async () => {
  fireEvent.click(screen.getByRole('button', { name: 'Cerrar' }));
  await flush();
};

/** Clasifica como «normal», guarda y comprueba que sale su aviso. */
async function classify(bff: Bff, name: string) {
  await classification.choose(name, 2);
  await bff.save(bff.puts.at(-1)!);
  expect(notice(name), name).toBe(recalculatedAllow);
  expect(announcer().textContent, name).toBe(announcedAllow);
}

test('Revision_una_relectura_en_marcha_no_borra_el_aviso_de_lo_guardado_mientras_leia', async () => {
  const { bff } = await openServer([tool('edit_task')]);

  const stale = await startReread(bff);
  await classify(bff, 'edit_task');
  const said = announcements(announcer());
  await finishReread(bff, stale);

  expect(classification.chosen('edit_task')).toBe('normal');
  expect(notice('edit_task')).toBe(recalculatedAllow);
  await closeDialog();
  expect(notice('edit_task')).toBe(recalculatedAllow);
  expect(said, 'se ha vuelto a anunciar').toEqual([]);
});

test('Revision_una_relectura_quita_el_aviso_de_antes_de_pulsar_y_conserva_el_de_mientras_leia', async () => {
  const { bff } = await openServer([tool('edit_task'), tool('create_task')]);
  await classify(bff, 'create_task');

  const stale = await startReread(bff);
  await classify(bff, 'edit_task');
  const said = announcements(announcer());
  await finishReread(bff, stale);

  expect(notice('create_task')).toBe('');
  expect(notice('edit_task')).toBe(recalculatedAllow);
  await closeDialog();
  expect(notice('create_task')).toBe('');
  expect(notice('edit_task')).toBe(recalculatedAllow);
  expect(said, 'se ha vuelto a anunciar').toEqual([]);
});

test('Revision_al_cerrar_el_dialogo_se_anuncia_solo_lo_que_recalculo_la_relectura', async () => {
  const { bff } = await openServer([tool('edit_task'), tool('create_task')]);

  const stale = await startReread(bff);
  await classify(bff, 'edit_task');
  const said = announcements(announcer());
  // La relectura encuentra que las anotaciones de la otra herramienta han cambiado.
  await finishReread(bff, stale, [tool('create_task', { classification: 1, policy: 1 })]);

  expect(notice('edit_task')).toBe(recalculatedAllow);
  expect(notice('create_task')).toBe(recalculatedAllow);
  // Con el diálogo modal delante no se anuncia.
  expect(said).toEqual([]);
  await closeDialog();
  expect(notice('edit_task')).toBe(recalculatedAllow);
  expect(notice('create_task')).toBe(recalculatedAllow);
  expect(announcer().textContent).toBe(announcedAllow);
  expect(said).toEqual([announcedAllow]);
});
