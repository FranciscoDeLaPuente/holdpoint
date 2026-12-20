// Filas de la I/O & Edge-Case Matrix de la spec 0.5.3 que no cubren AC-2, AC-3 ni AC-6.
import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { json, problem, renderApp, stubFetch, type FakeRequest } from '../../test/renderApp';

const me = { username: 'admin', displayName: 'Lucía', roles: [1] };
const isLogin = ({ method, path }: FakeRequest) => method === 'POST' && path === '/api/auth/login';

function loginCalls(fetchMock: ReturnType<typeof stubFetch>) {
  return fetchMock.mock.calls.filter(([input, init]) => {
    const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
    return url.endsWith('/api/auth/login') && (init?.method ?? 'GET').toUpperCase() === 'POST';
  }).length;
}

test('Matrix_entrar_sin_ruta_pedida_lleva_a_la_raiz_con_la_pagina_provisional', async () => {
  let signedIn = false;
  stubFetch((req) => {
    if (isLogin(req)) {
      signedIn = true;
      return json(200, me);
    }
    return signedIn ? json(200, me) : problem(401, 13, 'unauthenticated');
  });
  const user = userEvent.setup();
  const { router } = renderApp('/login');

  await user.type(await screen.findByLabelText('Usuario'), 'admin');
  await user.type(screen.getByLabelText('Contraseña'), 'prueba-admin');
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  await waitFor(() => expect(router.state.location.pathname).toBe('/'));
  expect((await screen.findByRole('heading', { level: 1 })).textContent).toBe('Holdpoint');
  expect(await screen.findByText('Has entrado como Lucía.')).toBeTruthy();
});

test('Matrix_campo_vacio_no_envia_y_el_campo_vacio_recibe_el_foco', async () => {
  const fetchMock = stubFetch((req) => (isLogin(req) ? json(200, me) : problem(401, 13, 'unauthenticated')));
  const user = userEvent.setup();
  renderApp('/login');
  const username = await screen.findByLabelText('Usuario');
  const password = screen.getByLabelText('Contraseña');
  const submit = screen.getByRole('button', { name: 'Entrar' });

  // Sin usuario.
  await user.type(password, 'prueba-admin');
  await user.click(submit);
  await waitFor(() => expect(document.activeElement).toBe(username));
  expect(loginCalls(fetchMock)).toBe(0);

  // Sin contraseña.
  await user.clear(password);
  await user.type(username, 'admin');
  await user.click(submit);
  await waitFor(() => expect(document.activeElement).toBe(password));
  expect(loginCalls(fetchMock)).toBe(0);
});

test('Matrix_esperando_respuesta_entrar_queda_desactivado_hasta_la_respuesta', async () => {
  let answer: (r: Response) => void = () => {};
  stubFetch((req) =>
    isLogin(req) ? new Promise<Response>((r) => (answer = r)) : problem(401, 13, 'unauthenticated'),
  );
  const user = userEvent.setup();
  renderApp('/login');

  await user.type(await screen.findByLabelText('Usuario'), 'admin');
  await user.type(screen.getByLabelText('Contraseña'), 'clave-mala');
  const submit = screen.getByRole('button', { name: 'Entrar' }) as HTMLButtonElement;
  await user.click(submit);

  await waitFor(() => expect(submit.disabled).toBe(true));
  answer(problem(401, 1, 'invalid_credentials'));
  await waitFor(() => expect((screen.getByRole('button', { name: 'Entrar' }) as HTMLButtonElement).disabled).toBe(false));
});

test.each([
  ['500', () => json(500, { type: 'about:blank', title: 'Internal Server Error', status: 500 }) as Response | Promise<Response>],
  ['502 sin cuerpo', () => new Response(null, { status: 502 }) as Response | Promise<Response>],
  ['red caída', () => Promise.reject(new TypeError('Failed to fetch')) as Promise<Response>],
])('Matrix_fallo_sin_code_muestra_el_generico_y_conserva_los_campos (%s)', async (_name, failure) => {
  stubFetch((req) => {
    if (!isLogin(req)) return problem(401, 13, 'unauthenticated');
    return failure();
  });
  const user = userEvent.setup();
  renderApp('/login');

  const username = (await screen.findByLabelText('Usuario')) as HTMLInputElement;
  const password = screen.getByLabelText('Contraseña') as HTMLInputElement;
  await user.type(username, 'admin');
  await user.type(password, 'prueba-admin');
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  expect(await screen.findByText('No se pudo completar. Inténtalo de nuevo.')).toBeTruthy();
  expect(username.value).toBe('admin');
  expect(password.value).toBe('prueba-admin');
});
