import type { Meta, StoryObj } from '@storybook/react-vite';
import { TextField } from './TextField';

const meta = {
  title: 'ui/TextField',
  component: TextField,
  args: { label: 'Etiqueta', defaultValue: 'valor' },
} satisfies Meta<typeof TextField>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {};
export const WithError: Story = { args: { invalid: true } };
export const Disabled: Story = { args: { disabled: true } };
export const WithErrorText: Story = { args: { error: 'Ese valor no es válido.' } };
export const WithHint: Story = { args: { hint: 'Opcional.' } };
