import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { expect, test } from 'vitest';
import { NavItem } from './NavItem';

test('NavItem_activo_marca_aria_current_page_y_el_inactivo_no', () => {
  render(
    <MemoryRouter>
      <NavItem href="/inbox" active>Bandeja</NavItem>
      <NavItem href="/servers">Servidores</NavItem>
    </MemoryRouter>,
  );
  expect(screen.getByRole('link', { name: 'Bandeja' }).getAttribute('aria-current')).toBe('page');
  expect(screen.getByRole('link', { name: 'Servidores' }).getAttribute('aria-current')).toBeNull();
  expect(screen.getByRole('link', { name: 'Servidores' }).getAttribute('href')).toBe('/servers');
});
