import type { Meta, StoryObj } from '@storybook/react-vite';
import { AppShell } from './AppShell';

const meta = {
  title: 'ui/AppShell',
  component: AppShell,
  args: { nav: <nav aria-label="Principal">Navegación</nav>, children: <h1>Contenido</h1> },
} satisfies Meta<typeof AppShell>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {};
