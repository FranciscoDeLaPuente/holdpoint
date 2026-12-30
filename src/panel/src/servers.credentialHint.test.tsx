// #96 (spec 96), C-10: el texto de ayuda bajo «Credencial», que forma parte de su descripción accesible.
import { fireEvent, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { renderApp } from './test/renderApp';
import { describedText, failure, fields, fill, stubBff, submitButton, valid } from './test/servers';

const initial = 'Opcional. Déjala vacía si el servidor no la pide.';
const erased = 'La credencial se ha borrado. Escríbela de nuevo si el servidor la pide.';

// La ayuda está en la descripción del campo y la otra no está, ni en ella ni en la pantalla.
function expectHint(credential: HTMLInputElement, hint: string) {
  const other = hint === initial ? erased : initial;
  expect(describedText(credential)).toContain(hint);
  expect(describedText(credential)).not.toContain(other);
  expect(screen.queryByText(other)).toBeNull();
}

// Abre el alta con un bff que deja cada envío en vuelo, rellena los campos y envía.
async function send(values: Partial<typeof valid> = {}) {
  const user = userEvent.setup();
  const bff = stubBff();
  renderApp('/servers/new');
  const inputs = await fill(values);
  await user.click(submitButton());
  await waitFor(() => expect(bff.pending).toHaveLength(1));
  return { user, bff, inputs };
}

// Responde con un fallo y espera a que se haya pintado.
async function fail(bff: ReturnType<typeof stubBff>, index: number, response: Response) {
  bff.pending[index].respond(response);
  await waitFor(() => expect(screen.queryByRole('button', { name: 'Conectando…' })).toBeNull());
}

test('C10_al_abrir_el_alta_la_ayuda_se_ve_y_describe_el_campo_sin_cambiar_su_etiqueta', async () => {
  stubBff();
  renderApp('/servers/new');
  const { credential } = await fields();

  expectHint(credential, initial);
  expect(screen.getByText(initial).closest('[hidden], [aria-hidden="true"]')).toBeNull();
  expect([...credential.labels!].map((label) => label.textContent)).toEqual(['Credencial']);
  expect(credential.getAttribute('aria-invalid')).toBe('false');
});

test.each([
  ['el_código_22', () => failure(422, 22)],
  ['el_código_2', () => failure(422, 2, 1)],
  ['un_409_de_nombre_repetido', () => failure(409, 4)],
])('C10_tras_un_fallo_con_credencial_con_%s_la_ayuda_avisa_de_que_se_ha_borrado', async (_, response) => {
  const { bff, inputs } = await send();

  await fail(bff, 0, response());

  await waitFor(() => expectHint(inputs.credential, erased));
  expect(inputs.credential.value).toBe('');
  expect(screen.getByText(erased).closest('[hidden], [aria-hidden="true"]')).toBeNull();
  expect([...inputs.credential.labels!].map((label) => label.textContent)).toEqual(['Credencial']);
});

test('C10_escribir_en_la_credencial_devuelve_la_ayuda_inicial_y_en_nombre_o_url_no_la_cambia', async () => {
  const { user, bff, inputs } = await send();
  await fail(bff, 0, failure(422, 22));
  await waitFor(() => expectHint(inputs.credential, erased));

  await user.type(inputs.name, 'x');
  expectHint(inputs.credential, erased);
  await user.type(inputs.url, 'x');
  expectHint(inputs.credential, erased);

  await user.type(inputs.credential, 'n');
  expectHint(inputs.credential, initial);
  // Borrar lo escrito no recupera el aviso: ya se ha escrito en el campo.
  await user.clear(inputs.credential);
  expectHint(inputs.credential, initial);
});

test.each([22, 2])('C10_tras_un_fallo_sin_credencial_con_el_codigo_%d_la_ayuda_no_cambia', async (code) => {
  const { bff, inputs } = await send({ credential: '' });

  await fail(bff, 0, failure(422, code, code === 2 ? 1 : undefined));

  await screen.findByRole('alert');
  expectHint(inputs.credential, initial);
});

test('C10_sin_credencial_enviada_la_ayuda_no_cambia_aunque_se_escriba_mientras_conecta', async () => {
  const { bff, inputs } = await send({ credential: '' });
  fireEvent.change(inputs.credential, { target: { value: 'escrita-tarde-de-prueba' } });

  await fail(bff, 0, failure(422, 22));

  await screen.findByRole('alert');
  expectHint(inputs.credential, initial);
});

test('C10_al_reenviar_sin_credencial_tras_un_fallo_con_ella_sale_la_ayuda_inicial', async () => {
  const { user, bff, inputs } = await send();
  await fail(bff, 0, failure(422, 22));
  await waitFor(() => expectHint(inputs.credential, erased));

  await user.click(submitButton());

  await waitFor(() => expect(bff.pending).toHaveLength(2));
  await screen.findByRole('button', { name: 'Conectando…' });
  expectHint(inputs.credential, initial);

  await fail(bff, 1, failure(422, 22));

  await screen.findByRole('alert');
  expectHint(inputs.credential, initial);
});

test('C10_con_mas_de_4096_caracteres_el_error_sustituye_a_la_ayuda_y_al_corregirlo_vuelve', async () => {
  stubBff();
  renderApp('/servers/new');
  const { credential } = await fill({ credential: 'c'.repeat(4097) });

  expect(describedText(credential)).toBe('Máximo 4096 caracteres.');
  expect(screen.queryByText(initial)).toBeNull();
  expect(screen.queryByText(erased)).toBeNull();
  expect(credential.getAttribute('aria-invalid')).toBe('true');

  fireEvent.change(credential, { target: { value: 'c'.repeat(4096) } });

  expectHint(credential, initial);
  expect(screen.queryByText('Máximo 4096 caracteres.')).toBeNull();
  expect(credential.getAttribute('aria-invalid')).toBe('false');
});

test('C10_nombre_y_url_no_tienen_ayuda_ni_descripcion', async () => {
  stubBff();
  renderApp('/servers/new');
  const { name, url } = await fields();

  for (const input of [name, url]) {
    expect(input.getAttribute('aria-describedby')).toBeNull();
  }
  await fill();
  for (const input of [name, url]) {
    expect(input.getAttribute('aria-describedby')).toBeNull();
  }
});
