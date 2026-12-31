import type { Meta, StoryObj } from '@storybook/react-vite';
import { Classification, ClassificationSource } from '../../domain/enums';
import { t } from '../../i18n';
import { ClassificationSelect } from './ClassificationSelect';

const meta = {
  title: 'components/ClassificationSelect',
  component: ClassificationSelect,
  args: {
    toolName: 'edit_task',
    classification: Classification.Unannotated,
    source: ClassificationSource.Derived,
    onChange: () => {},
  },
} satisfies Meta<typeof ClassificationSelect>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {};
export const Saved: Story = {
  args: { classification: Classification.Normal, source: ClassificationSource.Manual, saved: true },
};
export const WithError: Story = { args: { error: t('error.toolNotFound') } };
