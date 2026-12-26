import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test, vi } from 'vitest';
import { ConfirmDialog } from './ConfirmDialog';

test('abre un diálogo modal con el foco en cancelar, avisa de cada elección y se cierra con open en false', async () => {
  const user = userEvent.setup();
  const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
  const onCancel = vi.fn();
  const onConfirm = vi.fn();
  const dialog = (open: boolean) => (
    <ConfirmDialog
      open={open}
      title="Título"
      message="Mensaje"
      cancelLabel="No"
      confirmLabel="Sí"
      onCancel={onCancel}
      onConfirm={onConfirm}
    />
  );
  const view = render(dialog(true));

  expect(screen.getByRole('dialog', { name: 'Título' }).textContent).toContain('Mensaje');
  expect(showModal).toHaveBeenCalled();
  expect(document.activeElement).toBe(screen.getByRole('button', { name: 'No' }));

  await user.click(screen.getByRole('button', { name: 'Sí' }));
  expect(onConfirm).toHaveBeenCalledOnce();

  view.rerender(dialog(false));
  expect(document.querySelector('dialog[open]')).toBeNull();

  view.rerender(dialog(true));
  onCancel.mockClear();
  await user.click(screen.getByRole('button', { name: 'No' }));
  expect(onCancel).toHaveBeenCalledOnce();

  view.rerender(dialog(false));
  view.rerender(dialog(true));
  onCancel.mockClear();
  await user.keyboard('{Escape}');
  expect(onCancel).toHaveBeenCalledOnce();
});
