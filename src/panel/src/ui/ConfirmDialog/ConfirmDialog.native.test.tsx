import { act, render } from '@testing-library/react';
import { expect, test, vi } from 'vitest';
import { ConfirmDialog } from './ConfirmDialog';

test('si el navegador lo cierra estando abierto, cancela una vez y puede volver a abrirse', () => {
  const onCancel = vi.fn();
  const dialog = (open: boolean) => (
    <ConfirmDialog
      open={open}
      title="Título"
      message="Mensaje"
      cancelLabel="No"
      confirmLabel="Sí"
      onCancel={onCancel}
      onConfirm={() => {}}
    />
  );
  const view = render(dialog(true));
  const element = view.container.querySelector('dialog')!;
  expect(element.open).toBe(true);

  act(() => element.close());
  expect(onCancel).toHaveBeenCalledOnce();

  view.rerender(dialog(false));
  view.rerender(dialog(true));
  expect(element.open).toBe(true);
  expect(onCancel).toHaveBeenCalledOnce();
});
