import { render, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { TextField } from './TextField';

test('la etiqueta queda asociada al campo y invalid marca aria-invalid', () => {
  render(<TextField label="Etiqueta" invalid />);
  expect(screen.getByLabelText('Etiqueta').getAttribute('aria-invalid')).toBe('true');
});
