import type { Meta, StoryObj } from '@storybook/react-vite';
import { Policy, PolicySource } from '../../domain/enums';
import { t } from '../../i18n';
import { PolicySelect } from './PolicySelect';

const meta = {
  title: 'components/PolicySelect',
  component: PolicySelect,
  args: { toolName: 'delete_task', policy: Policy.RequireApproval, source: PolicySource.Proposed, onChange: () => {} },
} satisfies Meta<typeof PolicySelect>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {};
export const Saved: Story = { args: { policy: Policy.Block, source: PolicySource.Manual, saved: true } };
export const Recalculated: Story = { args: { policy: Policy.Allow, recalculated: Policy.Allow } };
export const WithError: Story = { args: { error: t('error.toolNotFound') } };
