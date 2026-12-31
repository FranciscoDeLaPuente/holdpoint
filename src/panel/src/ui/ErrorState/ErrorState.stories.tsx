import type { Meta, StoryObj } from '@storybook/react-vite';
import { ErrorState } from './ErrorState';

const meta = {
  title: 'ui/ErrorState',
  component: ErrorState,
  args: { message: 'No se pudo completar.' },
} satisfies Meta<typeof ErrorState>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {};
export const WithRetry: Story = { args: { retryLabel: 'Reintentar', onRetry: () => {} } };
