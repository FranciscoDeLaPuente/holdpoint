import { render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { expect, test } from 'vitest';
import { ServerTable } from './ServerTable';

const server = (id: string, name: string) => ({
  id,
  name,
  url: `https://${name}.ejemplo.local/mcp`,
  toolCount: 3,
  toolsReadAt: '2026-11-27T09:42:00Z',
});

test('pinta una fila por servidor, con el nombre enlazado a su pantalla', () => {
  render(
    <MemoryRouter>
      <ServerTable servers={[server('a', 'tareas'), server('b', 'notas')]} />
    </MemoryRouter>,
  );
  const rows = screen.getAllByRole('row').slice(1);
  expect(rows).toHaveLength(2);
  expect(within(rows[0]).getByRole('link', { name: 'tareas' }).getAttribute('href')).toBe('/servers/a');
  expect(within(rows[1]).getByRole('link', { name: 'notas' }).getAttribute('href')).toBe('/servers/b');
});
