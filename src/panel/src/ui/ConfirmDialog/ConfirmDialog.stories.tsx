import type { Meta, StoryObj } from '@storybook/react-vite';
import { ConfirmDialog } from './ConfirmDialog';

const noop = () => {};

const meta = {
  title: 'ui/ConfirmDialog',
  component: ConfirmDialog,
  args: {
    open: true,
    title: '¿Salir?',
    message: 'Se perderá lo que está en curso.',
    cancelLabel: 'Seguir',
    confirmLabel: 'Salir',
    onCancel: noop,
    onConfirm: noop,
  },
} satisfies Meta<typeof ConfirmDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

// Los dos temas abren un modal centrado y uno taparía al otro: se separan arriba y abajo.
export const Open: Story = {
  decorators: [
    (Story) => (
      <>
        <style>
          {'[data-tema="claro"] dialog { margin-top: 10vh; margin-bottom: auto; }' +
            '[data-tema="oscuro"] dialog { margin-top: auto; margin-bottom: 10vh; }'}
        </style>
        <Story />
      </>
    ),
  ],
};
