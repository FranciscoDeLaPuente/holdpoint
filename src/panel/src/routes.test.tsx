import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { json, problem, renderApp, stubFetch } from './test/renderApp';

test('AC3_sin_sesion_un_401_con_code_13_lleva_a_login_y_al_entrar_vuelve_a_la_ruta', async () => {
  let signedIn = false;
  const me = { username: 'admin', displayName: 'Lucía', roles: [1, 2] };
  const fetchMock = stubFetch(({ method, path }) => {
    if (method === 'POST' && path === '/api/auth/login') {
      signedIn = true;
      return json(200, me);
    }
    if (path.startsWith('/api/')) {
      return signedIn ? json(200, me) : problem(401, 13, 'unauthenticated');
    }
    return problem(404, 19, 'invalid_request');
  });
  const user = userEvent.setup();
  const { router } = renderApp('/inbox');

  await waitFor(() => expect(router.state.location.pathname).toBe('/login'));
  // /api/auth/me se pide una sola vez (sin reintentos) antes de llegar a /login.
  const meCalls = fetchMock.mock.calls.filter(([input]) => {
    const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
    return url.endsWith('/api/auth/me');
  });
  expect(meCalls.length).toBe(1);

  await user.type(await screen.findByLabelText('Usuario'), 'admin');
  await user.type(screen.getByLabelText('Contraseña'), 'prueba-admin');
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  await waitFor(() => expect(router.state.location.pathname).toBe('/inbox'));
});
