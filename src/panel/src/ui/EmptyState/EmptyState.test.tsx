import { render, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { EmptyState } from './EmptyState';

test('muestra el mensaje y la acción que recibe', () => {
  render(<EmptyState message="Sin elementos" action={<button type="button">Crear</button>} />);
  expect(screen.getByText('Sin elementos')).toBeTruthy();
  expect(screen.getByRole('button', { name: 'Crear' })).toBeTruthy();
});
