import { screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { json, renderApp, stubFetch } from '../../test/renderApp';

// Con un fallo que no es ApiError (red caída), createQueryClient reintenta 2 veces con la espera
// por defecto de TanStack Query (1 s y 2 s): de ahí los 5 s de espera de findByText.
test.each([
  ['500', () => json(500, { type: 'about:blank', title: 'Internal Server Error', status: 500 }) as Response | Promise<Response>],
  ['red caída', () => Promise.reject(new TypeError('Failed to fetch')) as Promise<Response>],
])(
  'Home_si_me_falla_sin_401_muestra_el_titulo_y_el_error_generico (%s)',
  async (_name, failure) => {
    stubFetch(() => failure());
    renderApp('/');

    expect(await screen.findByText('No se pudo completar. Inténtalo de nuevo.', {}, { timeout: 5000 })).toBeTruthy();
    expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('Holdpoint');
  },
  10000,
);
