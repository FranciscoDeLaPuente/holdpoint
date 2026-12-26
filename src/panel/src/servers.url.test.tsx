// Issue #91: el alta con una URL sin http:// ni https:// avisa bajo el campo y no envía nada.
import { screen } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { renderApp } from './test/renderApp';
import { describedText, fill, stubBff, submitButton, valid } from './test/servers';

const invalidUrl = 'Escribe una URL que empiece por http:// o https://.';
const noScheme = 'tareas.ejemplo.local/mcp';

// Abre el alta con los tres campos rellenos y la URL dada.
async function openWithUrl(url: string) {
  const bff = stubBff();
  renderApp('/servers/new');
  const inputs = await fill({ url });
  const posts = () => bff.calls('POST', '/api/servers');
  return { inputs, posts };
}

const ways: { way: string; send: (user: UserEvent, credential: HTMLInputElement) => Promise<void> }[] = [
  { way: 'con el botón', send: (user) => user.click(submitButton()) },
  // Intro desde la credencial, para que el foco en la URL no sea el de partida.
  { way: 'con Intro', send: (user, credential) => user.type(credential, '{Enter}') },
];
const badUrls = [
  { kind: 'sin esquema', url: noScheme },
  { kind: 'con otro esquema', url: 'ftp://tareas.ejemplo.local/mcp' },
];
const cases = badUrls.flatMap((bad) => ways.map((way) => ({ ...bad, ...way })));

test.each(cases)('Issue91_url_no_valida ($kind, $way) avisa bajo el campo y no envia', async ({ url, send }) => {
  const user = userEvent.setup();
  const { inputs, posts } = await openWithUrl(url);

  await send(user, inputs.credential);

  expect(describedText(inputs.url)).toBe(invalidUrl);
  expect(inputs.url.getAttribute('aria-invalid')).toBe('true');
  expect(screen.queryByRole('alert')).toBeNull();
  expect(document.activeElement).toBe(inputs.url);
  expect(posts()).toHaveLength(0);
  expect([inputs.name.value, inputs.url.value, inputs.credential.value]).toEqual([valid.name, url, valid.credential]);
  expect(submitButton().disabled).toBe(false);
});

test('Issue91_no_avisa_mientras_se_escribe', async () => {
  const user = userEvent.setup();
  const { inputs } = await openWithUrl('');

  await user.type(inputs.url, noScheme);

  expect(describedText(inputs.url)).toBe('');
  expect(inputs.url.getAttribute('aria-invalid')).toBe('false');
  expect(submitButton().disabled).toBe(false);
});

test('Issue91_el_aviso_desaparece_al_cambiar_la_url', async () => {
  const user = userEvent.setup();
  const { inputs } = await openWithUrl(noScheme);
  await user.click(submitButton());
  expect(describedText(inputs.url)).toBe(invalidUrl);

  await user.type(inputs.url, 'x');

  expect(describedText(inputs.url)).toBe('');
  expect(inputs.url.getAttribute('aria-invalid')).toBe('false');
});

test('Issue91_con_la_url_corregida_el_envio_hace_un_post', async () => {
  const user = userEvent.setup();
  const { inputs, posts } = await openWithUrl(noScheme);
  await user.click(submitButton());
  expect(posts()).toHaveLength(0);

  await user.clear(inputs.url);
  await user.type(inputs.url, valid.url);
  await user.click(submitButton());

  expect(posts()).toHaveLength(1);
  expect(JSON.parse(posts()[0][1]!.body as string)).toEqual(valid);
});

test.each([
  { kind: 'con espacios alrededor', url: `  ${valid.url}  ` },
  { kind: 'con el esquema en mayusculas', url: 'HTTPS://tareas.ejemplo.local/mcp' },
])('Issue91_url_aceptada ($kind)', async ({ url }) => {
  const user = userEvent.setup();
  const { inputs, posts } = await openWithUrl(url);

  await user.click(submitButton());

  expect(posts()).toHaveLength(1);
  expect(describedText(inputs.url)).toBe('');
});
