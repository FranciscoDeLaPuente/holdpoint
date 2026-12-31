import type { Meta, StoryObj } from '@storybook/react-vite';
import { t } from '../../i18n';
import { errorText } from '../../i18n/errors';
import { ConnectionFailureReason, ErrorCode } from '../../domain/enums';
import { ServerForm } from './ServerForm';

const noop = () => {};
const empty = { name: '', url: '', credential: '' };
const filled = { name: 'gestor-tareas', url: 'https://tareas.ejemplo.local/mcp', credential: 'secreto-de-ejemplo' };

const meta = {
  title: 'components/ServerForm',
  component: ServerForm,
  args: { values: filled, connecting: false, onChange: noop, onSubmit: noop, onCancel: noop },
} satisfies Meta<typeof ServerForm>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Empty: Story = { args: { values: empty } };
export const Filled: Story = {};
export const Connecting: Story = { args: { connecting: true } };
export const ConnectionError: Story = {
  args: {
    values: { ...filled, credential: '' },
    error: errorText(ErrorCode.ServerUnreachable, ConnectionFailureReason.Timeout),
  },
};
export const NameTaken: Story = {
  args: { values: { ...filled, credential: '' }, nameError: t('error.serverNameTaken') },
};
export const TooLong: Story = { args: { values: { ...filled, name: 'n'.repeat(101) } } };
// El aviso solo sale al enviar: la historia envía los dos formularios (claro y oscuro).
export const InvalidUrl: Story = {
  args: { values: { ...filled, url: 'tareas.ejemplo.local/mcp' } },
  play: ({ canvasElement }) => {
    canvasElement.querySelectorAll('form').forEach((form) => form.requestSubmit());
  },
};
