import type { Meta, StoryObj } from '@storybook/react-vite';
import { Select } from './Select';

const meta = {
  title: 'ui/Select',
  component: Select,
  args: {
    label: 'Etiqueta',
    defaultValue: '2',
    children: (
      <>
        <option value="1">Primera opción</option>
        <option value="2">Segunda opción</option>
      </>
    ),
  },
} satisfies Meta<typeof Select>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {};
