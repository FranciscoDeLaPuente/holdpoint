import { render, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { Button } from './Button';

test('el botón es de tipo button por defecto y respeta disabled', () => {
  render(<Button disabled>Etiqueta</Button>);
  const button = screen.getByRole('button', { name: 'Etiqueta' }) as HTMLButtonElement;
  expect(button.type).toBe('button');
  expect(button.disabled).toBe(true);
});
