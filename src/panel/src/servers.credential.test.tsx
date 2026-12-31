// #96 (spec 96), C-7, C-8 y C-9: la credencial es opcional en el alta.
import { fireEvent, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { renderApp } from './test/renderApp';
import { failure, fill, stubBff, submitButton, valid } from './test/servers';

const rejected = 'El servidor no aceptó la credencial. No se ha guardado nada.';
const required = 'El servidor pide una credencial. No se ha guardado nada.';

const alertText = () => screen.queryByRole('alert')?.textContent ?? '';
const sentBody = (call: unknown[]) => JSON.parse((call[1] as RequestInit).body as string) as unknown;

// Abre el alta con un bff que deja cada envío en vuelo y rellena los campos.
async function openSignup(values: Partial<typeof valid> = {}) {
  const user = userEvent.setup();
  const bff = stubBff();
  renderApp('/servers/new');
  const inputs = await fill(values);
  return { user, bff, inputs };
}

test('C7_con_la_credencial_vacia_se_puede_registrar_y_se_envia_null', async () => {
  const { user, bff } = await openSignup({ credential: '' });
  expect(submitButton().disabled).toBe(false);

  await user.click(submitButton());

  await waitFor(() => expect(bff.calls('POST', '/api/servers')).toHaveLength(1));
  expect(sentBody(bff.calls('POST', '/api/servers')[0])).toEqual({ name: valid.name, url: valid.url, credential: null });
});

test('C7_con_la_credencial_solo_con_espacios_registrar_sigue_desactivado_y_no_se_envia', async () => {
  const { user, bff, inputs } = await openSignup({ credential: '   ' });
  expect(submitButton().disabled).toBe(true);

  await user.type(inputs.credential, '{Enter}');

  expect(bff.calls('POST', '/api/servers')).toHaveLength(0);
});

test('C8_un_22_sin_haber_enviado_credencial_avisa_de_que_el_servidor_pide_una', async () => {
  const { user, bff } = await openSignup({ credential: '' });
  await user.click(submitButton());
  await waitFor(() => expect(bff.pending).toHaveLength(1));

  bff.pending[0].respond(failure(422, 22));

  await waitFor(() => expect(alertText()).toContain(required));
  expect(alertText()).not.toContain(rejected);
});

test('C8_C9_un_22_habiendola_enviado_dice_que_no_la_acepto_tambien_con_el_campo_ya_vaciado', async () => {
  const { user, bff, inputs } = await openSignup();
  await user.click(submitButton());
  await waitFor(() => expect(bff.pending).toHaveLength(1));

  bff.pending[0].respond(failure(422, 22));

  await waitFor(() => expect(inputs.credential.value).toBe(''));
  expect(alertText()).toContain(rejected);
  expect(alertText()).not.toContain(required);
});

test('C9_tras_un_rechazo_con_credencial_reintentar_sin_ella_avisa_de_que_el_servidor_pide_una', async () => {
  const { user, bff, inputs } = await openSignup();
  await user.click(submitButton());
  await waitFor(() => expect(bff.pending).toHaveLength(1));
  bff.pending[0].respond(failure(422, 22));
  await waitFor(() => expect(inputs.credential.value).toBe(''));
  expect(submitButton().disabled, 'se puede reintentar sin credencial').toBe(false);

  await user.click(submitButton());
  await waitFor(() => expect(bff.pending).toHaveLength(2));
  bff.pending[1].respond(failure(422, 22));

  await waitFor(() => expect(alertText()).toContain(required));
  expect(sentBody(bff.calls('POST', '/api/servers')[1])).toMatchObject({ credential: null });
});

test('C9_escribir_una_credencial_despues_del_aviso_no_cambia_el_aviso', async () => {
  const { user, bff, inputs } = await openSignup({ credential: '' });
  await user.click(submitButton());
  await waitFor(() => expect(bff.pending).toHaveLength(1));
  bff.pending[0].respond(failure(422, 22));
  await waitFor(() => expect(alertText()).toContain(required));

  fireEvent.change(inputs.credential, { target: { value: 'otra-de-prueba' } });

  expect(alertText()).toContain(required);
});

test('C9_escribir_una_credencial_mientras_conecta_sin_ella_no_cambia_el_aviso_y_despues_se_borra', async () => {
  const { user, bff, inputs } = await openSignup({ credential: '' });
  await user.click(submitButton());
  await waitFor(() => expect(bff.pending).toHaveLength(1));
  fireEvent.change(inputs.credential, { target: { value: 'escrita-tarde-de-prueba' } });

  bff.pending[0].respond(failure(422, 22));

  await waitFor(() => expect(alertText()).toContain(required));
  expect(inputs.credential.value).toBe('');
});

test('C9_borrar_la_credencial_mientras_conecta_con_ella_no_cambia_el_aviso', async () => {
  const { user, bff, inputs } = await openSignup();
  await user.click(submitButton());
  await waitFor(() => expect(bff.pending).toHaveLength(1));
  fireEvent.change(inputs.credential, { target: { value: '' } });

  bff.pending[0].respond(failure(422, 22));

  await waitFor(() => expect(alertText()).toContain(rejected));
  expect(alertText()).not.toContain(required);
});
