import type { Meta, StoryObj } from '@storybook/react-vite';
import { Button } from '../Button/Button';
import { TextField } from '../TextField/TextField';
import { FormDialog } from './FormDialog';

const meta = {
  title: 'ui/FormDialog',
  component: FormDialog,
  args: {
    title: 'Alta de elemento',
    onCancel: () => {},
    children: (
      <form>
        <TextField label="Nombre" />
        <Button>Guardar</Button>
      </form>
    ),
  },
} satisfies Meta<typeof FormDialog>;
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
