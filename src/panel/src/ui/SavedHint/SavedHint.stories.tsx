import type { Meta, StoryObj } from '@storybook/react-vite';
import { SavedHint } from './SavedHint';

const meta = {
  title: 'ui/SavedHint',
  component: SavedHint,
  args: { text: '✔ Guardado' },
} satisfies Meta<typeof SavedHint>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {};
