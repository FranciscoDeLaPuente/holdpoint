import type { Meta, StoryObj } from '@storybook/react-vite';
import { t } from '../../i18n';
import { LoginView } from './LoginView';

const noop = () => {};

const meta = {
  title: 'pages/Login',
  component: LoginView,
  args: {
    username: '',
    password: '',
    submitting: false,
    error: null,
    onUsernameChange: noop,
    onPasswordChange: noop,
    onSubmit: noop,
  },
} satisfies Meta<typeof LoginView>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Initial: Story = {};
export const Submitting: Story = { args: { username: 'admin', password: 'clave', submitting: true } };
export const InvalidCredentials: Story = { args: { username: 'admin', error: t('error.invalidCredentials'), credentialsInvalid: true } };
export const GenericError: Story = { args: { username: 'admin', password: 'clave', error: t('error.generic') } };
