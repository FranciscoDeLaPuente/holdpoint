import { screen, waitFor, within } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { afterEach, expect, test, vi } from 'vitest';
import { json, problem, renderApp, stubFetch } from './test/renderApp';

// Issue #100: si falla «Volver a leer herramientas», el foco no se queda perdido, con el bff simulado.
const id = '0198c000-0000-7000-8000-000000000001';
const admin = { username: 'admin', displayName: 'Lucía', roles: [1] };
const buttonName = 'Volver a leer herramientas';

const sample = {
  id,
  name: 'Gestor de tareas',
  url: 'http://sample-server:8080/mcp',
  hasCredential: true,
  toolsReadAt: '2026-12-30T09:00:00Z',
  tools: [
    {
      id: 'id-list_tasks',
      name: 'list_tasks',
      description: null,
      classification: 1,
      classificationSource: 1,
      policy: 1,
      policySource: 1,
    },
  ],
};

const rejected = {
  status: 422,
  reply: () => problem(422, 22, 'credential_rejected'),
  text: 'El servidor no aceptó la credencial. No se ha cambiado nada.',
};
const unavailable = {
  status: 503,
  reply: () => problem(503, 20, 'gateway_unavailable'),
  text: 'No se pudo llegar a la pasarela. No se ha cambiado nada.',
};

afterEach(() => vi.restoreAllMocks());

/**
 * bff simulado con la respuesta de la relectura retenida: `answer` la entrega cuando la prueba quiere.
 */
function stubHeldServer(reply: () => Response) {
  const held = { answer: () => {} };
  stubFetch(({ method, path }) => {
    if (path === '/api/auth/me') return json(200, admin);
    if (method === 'GET' && path === `/api/servers/${id}`) return json(200, sample);
    if (method === 'POST' && path === `/api/servers/${id}/refresh`) {
      return new Promise<Response>((resolve) => (held.answer = () => resolve(reply())));
    }
    return problem(404, 19, 'invalid_request');
  });
  return held;
}

const button = () => screen.getByRole('button', { name: buttonName }) as HTMLButtonElement;

/**
 * Quita el foco de donde esté. Los navegadores lo hacen al desactivar el botón durante la lectura y jsdom no:
 * así la vuelta del foco no se cumple sola.
 */
function loseFocus() {
  const aux = document.body.appendChild(document.createElement('input'));
  aux.focus();
  aux.remove();
}

/** Pulsa el botón de releer en cuanto está disponible y pierde el foco como en el navegador. */
async function rereadLosingFocus(user: UserEvent) {
  await screen.findByRole('button', { name: buttonName });
  await waitFor(() => expect(button().disabled).toBe(false));
  await user.click(button());
  await waitFor(() => expect(button().disabled).toBe(true));
  loseFocus();
  expect(document.activeElement).toBe(document.body);
}

/** Espera a que el error esté a la vista y el botón vuelva a estar habilitado. */
async function errorShown(text: string) {
  expect(await screen.findByText(text)).toBeTruthy();
  await waitFor(() => expect(button().disabled).toBe(false));
}

test.each([rejected, unavailable])(
  'F1_el_foco_vuelve_al_boton_si_la_relectura_falla_con_un_$status',
  async ({ reply, text }) => {
    const user = userEvent.setup();
    const held = stubHeldServer(reply);
    renderApp(`/servers/${id}`);

    await rereadLosingFocus(user);
    held.answer();

    await errorShown(text);
    await waitFor(() => expect(document.activeElement).toBe(button()));
    expect(screen.getByText(text)).toBeTruthy();
  },
);

test('F2_si_la_persona_ya_puso_el_foco_en_otro_control_el_error_no_se_lo_quita', async () => {
  const user = userEvent.setup();
  const held = stubHeldServer(rejected.reply);
  renderApp(`/servers/${id}`);

  await rereadLosingFocus(user);
  const link = within(screen.getAllByRole('navigation')[0]).getAllByRole('link')[0];
  link.focus();
  expect(document.activeElement).toBe(link);
  held.answer();

  await errorShown(rejected.text);
  expect(document.activeElement).toBe(link);
});

test('F3_un_segundo_fallo_con_el_mismo_error_tambien_devuelve_el_foco', async () => {
  const user = userEvent.setup();
  const held = stubHeldServer(rejected.reply);
  renderApp(`/servers/${id}`);

  for (const round of [1, 2]) {
    await rereadLosingFocus(user);
    held.answer();

    await errorShown(rejected.text);
    await waitFor(() => expect(document.activeElement, `fallo ${round}`).toBe(button()));
  }
});
