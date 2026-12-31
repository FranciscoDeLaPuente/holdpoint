import type { Meta, StoryObj } from '@storybook/react-vite';
import { MessageDialog } from './MessageDialog';

const meta = {
  title: 'ui/MessageDialog',
  component: MessageDialog,
  args: {
    title: 'Título',
    message: 'Lo que ha pasado.',
    closeLabel: 'Cerrar',
    onClose: () => {},
  },
} satisfies Meta<typeof MessageDialog>;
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
