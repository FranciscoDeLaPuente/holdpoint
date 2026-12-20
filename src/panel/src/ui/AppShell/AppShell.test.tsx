import { render, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { AppShell } from './AppShell';

test('AppShell_pone_la_navegacion_y_el_contenido_dentro_de_main', () => {
  render(
    <AppShell nav={<nav aria-label="Principal" />}>
      <h1>Contenido</h1>
    </AppShell>,
  );
  expect(screen.getByRole('navigation', { name: 'Principal' })).toBeTruthy();
  expect(screen.getByRole('main').querySelector('h1')?.textContent).toBe('Contenido');
});
