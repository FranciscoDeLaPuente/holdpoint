import { fireEvent, render, screen } from '@testing-library/react';
import { expect, test, vi } from 'vitest';
import { ServerForm, type ServerFormProps } from './ServerForm';

const filled = { name: 'gestor-tareas', url: 'https://tareas.ejemplo.local/mcp', credential: 'secreto-de-prueba' };

function setup(props: Partial<ServerFormProps> = {}) {
  const callbacks = { onChange: vi.fn(), onSubmit: vi.fn(), onCancel: vi.fn() };
  const view = render(<ServerForm values={filled} connecting={false} {...callbacks} {...props} />);
  return { ...callbacks, ...view };
}

test('cada acción llama a su callback', () => {
  const { onChange, onSubmit, onCancel } = setup();

  for (const [label, field] of [['Nombre', 'name'], ['URL', 'url'], ['Credencial', 'credential']] as const) {
    fireEvent.change(screen.getByLabelText(label), { target: { value: `otro-${field}` } });
    expect(onChange).toHaveBeenLastCalledWith(field, `otro-${field}`);
  }
  fireEvent.click(screen.getByRole('button', { name: 'Registrar' }));
  expect(onSubmit).toHaveBeenCalledOnce();
  fireEvent.click(screen.getByRole('button', { name: 'Cancelar' }));
  expect(onCancel).toHaveBeenCalledOnce();
  expect(onSubmit).toHaveBeenCalledOnce();
});

test('enviar con un campo no válido o conectando no llama a onSubmit', () => {
  const cases: Partial<ServerFormProps>[] = [
    { values: { ...filled, name: '' } },
    { values: { ...filled, url: '   ' } },
    { values: { ...filled, credential: 'c'.repeat(4097) } },
    { connecting: true },
  ];
  for (const props of cases) {
    const { onSubmit, container, unmount } = setup(props);
    // El envío del formulario (Intro) no pasa por el botón desactivado.
    fireEvent.submit(container.querySelector('form')!);
    expect(onSubmit).not.toHaveBeenCalled();
    unmount();
  }
});

test('el error de longitud del nombre gana a nameError', () => {
  setup({ values: { ...filled, name: 'n'.repeat(101) }, nameError: 'Nombre repetido' });
  expect(screen.getByText('Máximo 100 caracteres.')).toBeTruthy();
  expect(screen.queryByText('Nombre repetido')).toBeNull();
});
