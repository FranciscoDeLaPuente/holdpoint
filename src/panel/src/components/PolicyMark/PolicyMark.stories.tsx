import type { Meta, StoryObj } from '@storybook/react-vite';
import { PolicySource } from '../../domain/enums';
import { PolicyMark } from './PolicyMark';

const meta = {
  title: 'components/PolicyMark',
  component: PolicyMark,
  args: { source: PolicySource.Proposed },
} satisfies Meta<typeof PolicyMark>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Proposed: Story = {};
export const Manual: Story = { args: { source: PolicySource.Manual } };
