import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { problem, renderApp, stubFetch } from '../../test/renderApp';

test('AC2_credenciales_incorrectas_muestra_el_error_vacia_la_contrasena_y_conserva_el_usuario', async () => {
  const fetchMock = stubFetch(({ method, path }) => {
    if (method === 'POST' && path === '/api/auth/login') return problem(401, 1, 'invalid_credentials');
    return problem(401, 13, 'unauthenticated');
  });
  const user = userEvent.setup();
  renderApp('/login');

  const username = await screen.findByLabelText('Usuario');
  const password = screen.getByLabelText('Contraseña');
  await user.type(username, 'admin');
  await user.type(password, 'clave-mala');
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  expect(await screen.findByText('Usuario o contraseña incorrectos.')).toBeTruthy();
  expect(
    fetchMock.mock.calls.some(([input, init]) => {
      const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
      return url.endsWith('/api/auth/login') && (init?.method ?? 'GET').toUpperCase() === 'POST';
    }),
  ).toBe(true);
  await waitFor(() => expect((password as HTMLInputElement).value).toBe(''));
  expect((username as HTMLInputElement).value).toBe('admin');
  // No dice cuál de los dos falla: ninguno se marca por separado.
  expect(username.getAttribute('aria-invalid')).toBe(password.getAttribute('aria-invalid'));
});
