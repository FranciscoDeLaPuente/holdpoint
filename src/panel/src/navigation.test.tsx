import { screen, waitFor, within } from '@testing-library/react';
import { expect, test } from 'vitest';
import { json, renderApp, stubFetch } from './test/renderApp';

type TestUser = { username: string; displayName: string; roles: number[] };

// Los cuatro usuarios de prueba de .env.example (roles: 1 Admin, 2 Approver, 3 Auditor).
const todo: TestUser = { username: 'todo', displayName: 'Todos los roles', roles: [1, 2, 3] };
const admin: TestUser = { username: 'admin', displayName: 'Administración', roles: [1] };
const responsable: TestUser = { username: 'responsable', displayName: 'Responsable', roles: [2] };
const auditor: TestUser = { username: 'auditor', displayName: 'Auditoría', roles: [3] };

function signedInAs(me: TestUser) {
  stubFetch(() => json(200, me));
}

test('AC4_la_navegacion_muestra_solo_las_pantallas_de_sus_roles_con_nombre_roles_y_salir', async () => {
  const cases = [
    { me: todo, screens: ['Bandeja', 'Servidores', 'Sesiones', 'Ajustes'], roles: 'Administración · Responsable · Auditoría' },
    { me: admin, screens: ['Servidores', 'Ajustes'], roles: 'Administración' },
    { me: responsable, screens: ['Bandeja', 'Sesiones'], roles: 'Responsable' },
    { me: auditor, screens: ['Sesiones'], roles: 'Auditoría' },
  ];
  for (const { me, screens, roles } of cases) {
    signedInAs(me);
    const { unmount } = renderApp('/');
    const nav = await screen.findByRole('navigation', { name: 'Principal' });
    expect(within(nav).getAllByRole('link').map((link) => link.textContent), me.username).toEqual(screens);
    expect(nav.textContent, me.username).toContain(me.displayName);
    expect(nav.textContent, me.username).toContain(roles);
    expect(within(nav).getByRole('button', { name: 'Salir' })).toBeTruthy();
    unmount();
  }
});

test('AC5_sin_ruta_pedida_llega_a_la_pantalla_inicial_con_el_orden_responsable_administrador_auditor', async () => {
  const cases = [
    { me: todo, path: '/inbox' },
    { me: responsable, path: '/inbox' },
    { me: admin, path: '/servers' },
    { me: auditor, path: '/sessions' },
  ];
  for (const { me, path } of cases) {
    signedInAs(me);
    const { router, unmount } = renderApp('/');
    await waitFor(() => expect(router.state.location.pathname, me.username).toBe(path));
    unmount();
  }
});

test('AC6_una_pantalla_de_otro_rol_muestra_sin_permiso_con_enlace_a_la_pantalla_inicial', async () => {
  const cases = [
    { me: admin, path: '/inbox', link: 'Ir a Servidores', href: '/servers' },
    { me: responsable, path: '/servers', link: 'Ir a Bandeja', href: '/inbox' },
    { me: auditor, path: '/settings', link: 'Ir a Sesiones', href: '/sessions' },
  ];
  for (const { me, path, link, href } of cases) {
    signedInAs(me);
    const { unmount } = renderApp(path);
    expect(await screen.findByText('No tienes permiso para ver esta pantalla.'), me.username).toBeTruthy();
    expect(screen.getByRole('link', { name: link }).getAttribute('href'), me.username).toBe(href);
    unmount();
  }
});

test('AC7_cada_pantalla_con_sesion_tiene_un_unico_h1_con_su_nombre_y_el_titulo_de_la_pestana', async () => {
  const cases = [
    { me: todo, path: '/inbox', name: 'Bandeja' },
    { me: todo, path: '/servers', name: 'Servidores' },
    { me: todo, path: '/sessions', name: 'Sesiones' },
    { me: todo, path: '/settings', name: 'Ajustes' },
    { me: auditor, path: '/settings', name: 'Sin permiso' },
  ];
  for (const { me, path, name } of cases) {
    signedInAs(me);
    const { unmount } = renderApp(path);
    await screen.findByRole('heading', { level: 1, name });
    expect(screen.getAllByRole('heading', { level: 1 }), path).toHaveLength(1);
    await waitFor(() => expect(document.title, path).toBe(`${name} · Holdpoint`));
    unmount();
  }
});
