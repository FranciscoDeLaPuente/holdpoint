// Pruebas pedidas por la revisión del Issue #91.
import { fireEvent, screen } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { renderApp } from './test/renderApp';
import { describedText, failure, fill, stubBff, submitButton, valid } from './test/servers';

const invalidUrl = 'Escribe una URL que empiece por http:// o https://.';
const nameTaken = 'Ya hay un servidor con ese nombre.';

// Escribe una URL sin esquema, reescribe la credencial (vaciada por el fallo anterior) y envía.
async function resubmitWithoutScheme(user: UserEvent, url: HTMLInputElement, credential: HTMLInputElement) {
  fireEvent.change(url, { target: { value: 'tareas.ejemplo.local/mcp' } });
  fireEvent.change(credential, { target: { value: valid.credential } });
  await user.click(submitButton());
}

test('Revision91_al_enviar_una_url_no_valida_se_borra_el_fallo_de_conexion_anterior', async () => {
  const user = userEvent.setup();
  const bff = stubBff({ register: () => failure(422, 2, 1) });
  renderApp('/servers/new');
  const { url, credential } = await fill();
  await user.click(submitButton());
  await screen.findByRole('alert');

  await resubmitWithoutScheme(user, url, credential);

  expect(screen.queryByRole('alert')).toBeNull();
  expect(describedText(url)).toBe(invalidUrl);
  expect(document.activeElement).toBe(url);
  expect(bff.calls('POST', '/api/servers')).toHaveLength(1);

  // Corregida la URL, sin enviar, el error anterior no vuelve.
  fireEvent.change(url, { target: { value: valid.url } });
  expect(screen.queryByRole('alert')).toBeNull();
});

test('Revision91_al_enviar_una_url_no_valida_se_borra_el_nombre_repetido_anterior', async () => {
  const user = userEvent.setup();
  stubBff({ register: () => failure(409, 4) });
  renderApp('/servers/new');
  const { name, url, credential } = await fill();
  await user.click(submitButton());
  // El 409 ha llegado cuando el nombre se describe con su error.
  await screen.findByText(nameTaken);

  fireEvent.change(name, { target: { value: 'otro-nombre' } });
  await resubmitWithoutScheme(user, url, credential);

  expect(describedText(url)).toBe(invalidUrl);
  expect(describedText(name)).toBe('');
});

test('Revision91_una_url_http_valida_hace_un_post', async () => {
  const user = userEvent.setup();
  const bff = stubBff();
  renderApp('/servers/new');
  const { url } = await fill({ url: 'http://tareas.ejemplo.local/mcp' });

  await user.click(submitButton());

  expect(bff.calls('POST', '/api/servers')).toHaveLength(1);
  expect(describedText(url)).toBe('');
});

test.each(['http:tareas.ejemplo.local/mcp', 'https:tareas.ejemplo.local/mcp'])(
  'Revision91_%s_sin_barras_se_rechaza_sin_post',
  async (badUrl) => {
    const user = userEvent.setup();
    const bff = stubBff();
    renderApp('/servers/new');
    const { url } = await fill({ url: badUrl });

    await user.click(submitButton());

    expect(describedText(url)).toBe(invalidUrl);
    expect(bff.calls('POST', '/api/servers')).toHaveLength(0);
  },
);
