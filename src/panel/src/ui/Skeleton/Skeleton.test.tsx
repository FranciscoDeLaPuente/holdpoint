import { render, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { Skeleton } from './Skeleton';

test('es un status con el nombre que recibe', () => {
  render(<Skeleton label="Esperando" />);
  expect(screen.getByRole('status', { name: 'Esperando' })).toBeTruthy();
});
