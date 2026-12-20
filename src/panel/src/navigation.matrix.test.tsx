import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { json, problem, renderApp, stubFetch } from './test/renderApp';

const lucia = { username: 'admin', displayName: 'Lucía', roles: [1, 2] };
const auditor = { username: 'auditor', displayName: 'Auditoría', roles: [3] };

function linkTexts(nav: HTMLElement) {
  return within(nav).getAllByRole('link').map((link) => link.textContent);
}

test('Matriz_admin_y_approver_en_la_raiz_van_a_la_bandeja_con_el_menu_completo_en_orden', async () => {
  stubFetch(() => json(200, lucia));
  const { router } = renderApp('/');
  await waitFor(() => expect(router.state.location.pathname).toBe('/inbox'));
  const nav = await screen.findByRole('navigation', { name: 'Principal' });
  expect(linkTexts(nav)).toEqual(['Bandeja', 'Servidores', 'Sesiones', 'Ajustes']);
});

test('Matriz_auditor_en_la_raiz_va_a_sesiones_con_solo_sesiones_en_el_menu', async () => {
  stubFetch(() => json(200, auditor));
  const { router } = renderApp('/');
  await waitFor(() => expect(router.state.location.pathname).toBe('/sessions'));
  const nav = await screen.findByRole('navigation', { name: 'Principal' });
  expect(linkTexts(nav)).toEqual(['Sesiones']);
});

test('Matriz_ruta_de_otro_rol_muestra_sin_permiso_con_el_menu_visible', async () => {
  for (const path of ['/settings', '/servers/x']) {
    stubFetch(() => json(200, auditor));
    const { router, unmount } = renderApp(path);
    expect(await screen.findByText('No tienes permiso para ver esta pantalla.'), path).toBeTruthy();
    expect(screen.getByRole('heading', { level: 1 }).textContent, path).toBe('Sin permiso');
    expect(linkTexts(screen.getByRole('navigation', { name: 'Principal' })), path).toEqual(['Sesiones']);
    expect(router.state.location.pathname, path).toBe(path);
    unmount();
  }
});

test('Matriz_ruta_desconocida_con_sesion_va_a_la_pantalla_inicial', async () => {
  stubFetch(() => json(200, lucia));
  const { router } = renderApp('/foo');
  await waitFor(() => expect(router.state.location.pathname).toBe('/inbox'));
});

test('Matriz_vuelta_tras_el_401_a_una_ruta_de_otro_rol_muestra_sin_permiso', async () => {
  let signedIn = false;
  stubFetch(({ method, path }) => {
    if (method === 'POST' && path === '/api/auth/login') {
      signedIn = true;
      return json(200, auditor);
    }
    return signedIn ? json(200, auditor) : problem(401, 13, 'unauthenticated');
  });
  const user = userEvent.setup();
  const { router } = renderApp('/settings');
  await waitFor(() => expect(router.state.location.pathname).toBe('/login'));

  await user.type(await screen.findByLabelText('Usuario'), 'auditor');
  await user.type(screen.getByLabelText('Contraseña'), 'prueba-auditor');
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  expect(await screen.findByText('No tienes permiso para ver esta pantalla.')).toBeTruthy();
});

test('Matriz_salir_llama_al_logout_va_a_login_y_no_deja_datos_del_usuario_anterior', async () => {
  let loggedOut = false;
  const fetchMock = stubFetch(({ method, path }) => {
    if (method === 'POST' && path === '/api/auth/logout') {
      loggedOut = true;
      return new Response(null, { status: 204 });
    }
    // Tras salir, /me no responde: si queda algo pintado, sale de la caché.
    return loggedOut ? new Promise<Response>(() => {}) : json(200, lucia);
  });
  const user = userEvent.setup();
  const { router } = renderApp('/inbox');
  await screen.findByText('Lucía', { exact: false });

  await user.click(await screen.findByRole('button', { name: 'Salir' }));

  await waitFor(() => expect(router.state.location.pathname).toBe('/login'));
  const logoutCalls = fetchMock.mock.calls.filter(([input, init]) => {
    const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
    return url.endsWith('/api/auth/logout') && (init?.method ?? 'GET').toUpperCase() === 'POST';
  });
  expect(logoutCalls).toHaveLength(1);

  await act(async () => {
    await router.navigate('/inbox');
  });
  await new Promise((resolve) => setTimeout(resolve, 200));
  expect(screen.queryByText('Lucía', { exact: false })).toBeNull();
  expect(screen.queryByRole('navigation', { name: 'Principal' })).toBeNull();
});

test('Matriz_salir_si_el_logout_falla_va_igualmente_a_login', async () => {
  stubFetch(({ method, path }) =>
    method === 'POST' && path === '/api/auth/logout' ? problem(500, 19, 'invalid_request') : json(200, lucia),
  );
  const user = userEvent.setup();
  const { router } = renderApp('/inbox');
  await user.click(await screen.findByRole('button', { name: 'Salir' }));
  await waitFor(() => expect(router.state.location.pathname).toBe('/login'));
});

test('Matriz_el_elemento_activo_del_menu_lleva_aria_current_page_tambien_en_una_subruta', async () => {
  const cases = [
    { me: lucia, path: '/inbox', active: 'Bandeja' },
    { me: { username: 'admin', displayName: 'Administración', roles: [1] }, path: '/servers/x', active: 'Servidores' },
  ];
  for (const { me, path, active } of cases) {
    stubFetch(() => json(200, me));
    const { unmount } = renderApp(path);
    const nav = await screen.findByRole('navigation', { name: 'Principal' });
    const current = within(nav)
      .getAllByRole('link')
      .filter((link) => link.getAttribute('aria-current') === 'page')
      .map((link) => link.textContent);
    expect(current, path).toEqual([active]);
    unmount();
  }
});
