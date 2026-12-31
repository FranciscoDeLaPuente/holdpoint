import { screen, waitFor, within } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { afterEach, expect, test, vi } from 'vitest';
import { json, problem, renderApp, stubFetch } from './test/renderApp';

// Issue #98: el resultado de «Volver a leer herramientas» sale en un diálogo, con el bff simulado.
const id = '0198c000-0000-7000-8000-000000000001';
const admin = { username: 'admin', displayName: 'Lucía', roles: [1] };
const buttonName = 'Volver a leer herramientas';
const dialogName = 'Herramientas leídas';
const summary = '2 nuevas, 1 retirada';

const tool = (name: string) => ({
  id: `id-${name}`,
  name,
  description: null,
  classification: 1,
  classificationSource: 1,
  policy: 1,
  policySource: 1,
});

const sample = {
  id,
  name: 'Gestor de tareas',
  url: 'http://sample-server:8080/mcp',
  hasCredential: true,
  toolsReadAt: '2026-12-30T09:00:00Z',
  tools: [tool('delete_task'), tool('list_tasks')],
};

const refreshed = (added: string[], retired: string[], changed: string[]) =>
  json(200, { added, retired, changed, server: sample });
const twoNewOneRetired = () => refreshed(['a', 'b'], ['c'], []);

afterEach(() => vi.restoreAllMocks());

/** bff simulado: GET del servidor y POST de su relectura. */
function stubServer(refresh: () => Response | Promise<Response>) {
  return stubFetch(({ method, path }) => {
    if (path === '/api/auth/me') return json(200, admin);
    if (method === 'GET' && path === `/api/servers/${id}`) return json(200, sample);
    if (method === 'POST' && path === `/api/servers/${id}/refresh`) return refresh();
    return problem(404, 19, 'invalid_request');
  });
}

const button = () => screen.getByRole('button', { name: buttonName }) as HTMLButtonElement;
const openDialog = () => document.querySelector('dialog[open]');
const resultDialog = () => screen.findByRole<HTMLDialogElement>('dialog', { name: dialogName });
const closeButton = (dialog: HTMLElement) => within(dialog).getByRole('button', { name: 'Cerrar' });

/** Pulsa el botón de releer en cuanto está disponible. */
async function reread(user: UserEvent) {
  await screen.findByRole('button', { name: buttonName });
  await waitFor(() => expect(button().disabled).toBe(false));
  await user.click(button());
}

/**
 * Quita el foco de donde esté. Los navegadores lo hacen al desactivar el botón durante la lectura y jsdom no:
 * así la vuelta del foco no se cumple sola.
 */
function loseFocus() {
  const aux = document.body.appendChild(document.createElement('input'));
  aux.focus();
  aux.remove();
}

/** Pulsa el botón con la respuesta retenida, pierde el foco como en el navegador y la entrega. */
async function rereadLosingFocus(user: UserEvent, answer: () => void) {
  await reread(user);
  await waitFor(() => expect(button().disabled).toBe(true));
  loseFocus();
  expect(document.activeElement).toBe(document.body);
  answer();
}

test('D1_una_relectura_correcta_abre_el_dialogo_modal_con_el_resumen_y_el_foco_en_Cerrar', async () => {
  const user = userEvent.setup();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  stubServer(twoNewOneRetired);
  renderApp(`/servers/${id}`);

  await reread(user);

  const dialog = await resultDialog();
  expect(showModal.mock.contexts).toContain(dialog);
  expect(within(dialog).getByText(summary)).toBeTruthy();
  expect(screen.getAllByText(summary)).toHaveLength(1);
  expect(document.activeElement).toBe(closeButton(dialog));
});

test('D2_Cerrar_y_Esc_lo_cierran_y_devuelven_el_foco_y_un_clic_fuera_no', async () => {
  const user = userEvent.setup();
  let answer = () => {};
  stubServer(() => new Promise<Response>((resolve) => (answer = () => resolve(twoNewOneRetired()))));
  renderApp(`/servers/${id}`);
  const closings: [string, (dialog: HTMLElement) => Promise<void>][] = [
    ['Cerrar', (dialog) => user.click(closeButton(dialog))],
    ['Esc', () => user.keyboard('{Escape}')],
  ];

  for (const [how, close] of closings) {
    await rereadLosingFocus(user, () => answer());
    const dialog = await resultDialog();

    // Un clic en el fondo de un <dialog> modal llega con el propio diálogo como destino.
    await user.click(dialog);
    expect(openDialog(), `clic fuera antes de ${how}`).toBe(dialog);
    expect(within(dialog).getByText(summary)).toBeTruthy();

    await close(dialog);

    await waitFor(() => expect(openDialog(), how).toBeNull());
    await waitFor(() => expect(document.activeElement, how).toBe(button()));
    expect(screen.queryByText(summary), how).toBeNull();
  }
});

test('D3_un_error_sale_en_la_pagina_sin_abrir_ningun_dialogo', async () => {
  const user = userEvent.setup();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  const cases: [() => Response, string][] = [
    [() => problem(422, 22, 'credential_rejected'), 'El servidor no aceptó la credencial. No se ha cambiado nada.'],
    [() => problem(503, 20, 'gateway_unavailable'), 'No se pudo llegar a la pasarela. No se ha cambiado nada.'],
  ];
  for (const [reply, text] of cases) {
    stubServer(reply);
    const view = renderApp(`/servers/${id}`);

    await reread(user);

    expect(await screen.findByText(text)).toBeTruthy();
    expect(openDialog()).toBeNull();
    expect(showModal).not.toHaveBeenCalled();
    view.unmount();
  }
});

test('D4_otra_relectura_correcta_vuelve_a_abrirlo_con_su_propio_resumen', async () => {
  const user = userEvent.setup();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  const replies: [() => Response, string][] = [
    [twoNewOneRetired, summary],
    [twoNewOneRetired, summary],
    [() => refreshed([], [], []), 'Sin cambios'],
  ];
  let next = 0;
  stubServer(() => replies[next++][0]());
  renderApp(`/servers/${id}`);

  for (const [round, [, text]] of replies.entries()) {
    await reread(user);

    const dialog = await resultDialog();
    expect(showModal.mock.contexts.at(-1), `relectura ${round + 1}`).toBe(dialog);
    expect(showModal).toHaveBeenCalledTimes(round + 1);
    expect(within(dialog).getByText(text)).toBeTruthy();
    expect(screen.getAllByText(text)).toHaveLength(1);

    await user.click(closeButton(dialog));
    await waitFor(() => expect(openDialog()).toBeNull());
  }
});
