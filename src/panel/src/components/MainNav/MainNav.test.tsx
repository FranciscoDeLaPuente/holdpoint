import { screen, within } from '@testing-library/react';
import { expect, test } from 'vitest';
import { json, renderApp, stubFetch } from '../../test/renderApp';

// Caso que venía de Home.test.tsx (0.5): si `me` falla sin un 401 con code 13, el contenido
// muestra el error genérico y la navegación no tiene elementos.
// Con un fallo que no es ApiError (red caída), createQueryClient reintenta 2 veces con la espera
// por defecto de TanStack Query (1 s y 2 s): de ahí los 5 s de espera de findByText.
test.each([
  ['500', () => json(500, { type: 'about:blank', title: 'Internal Server Error', status: 500 }) as Response | Promise<Response>],
  ['red caída', () => Promise.reject(new TypeError('Failed to fetch')) as Promise<Response>],
])(
  'MainNav_si_me_falla_sin_401_muestra_el_error_generico_y_la_navegacion_vacia (%s)',
  async (_name, failure) => {
    stubFetch(() => failure());
    renderApp('/');

    expect(await screen.findByText('No se pudo completar. Inténtalo de nuevo.', {}, { timeout: 5000 })).toBeTruthy();
    expect(screen.getAllByRole('heading', { level: 1 }).map((h) => h.textContent)).toEqual(['Holdpoint']);
    expect(document.title).toBe('Holdpoint');
    const nav = screen.getByRole('navigation', { name: 'Principal' });
    expect(within(nav).queryAllByRole('link')).toHaveLength(0);
    expect(within(nav).queryByRole('button', { name: 'Salir' })).toBeNull();
  },
  10000,
);
