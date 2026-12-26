import type { Meta, StoryObj } from '@storybook/react-vite';
import { MemoryRouter } from 'react-router';
import { ServerTable } from './ServerTable';

const meta = {
  title: 'components/ServerTable',
  component: ServerTable,
  args: {
    servers: [
      {
        id: '0198c000-0000-7000-8000-00000000000a',
        name: 'gestor-tareas',
        url: 'https://tareas.ejemplo.local/mcp',
        toolCount: 5,
        toolsReadAt: '2026-11-27T09:42:00Z',
      },
    ],
  },
  decorators: [
    (Story) => (
      <MemoryRouter>
        <Story />
      </MemoryRouter>
    ),
  ],
} satisfies Meta<typeof ServerTable>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {};
