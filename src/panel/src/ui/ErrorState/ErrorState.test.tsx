import { fireEvent, render, screen } from '@testing-library/react';
import { expect, test, vi } from 'vitest';
import { ErrorState } from './ErrorState';

test('el mensaje va en un alert y solo hay botón si se puede reintentar', () => {
  const view = render(<ErrorState message="Algo falló" />);
  expect(screen.getByRole('alert').textContent).toContain('Algo falló');
  expect(screen.queryByRole('button')).toBeNull();
  view.unmount();

  const onRetry = vi.fn();
  render(<ErrorState message="Algo falló" retryLabel="Otra vez" onRetry={onRetry} />);
  fireEvent.click(screen.getByRole('button', { name: 'Otra vez' }));
  expect(onRetry).toHaveBeenCalledOnce();
});
