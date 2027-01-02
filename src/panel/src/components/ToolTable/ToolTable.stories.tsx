import type { Meta, StoryObj } from '@storybook/react-vite';
import { Classification, ClassificationSource, Policy, PolicySource } from '../../domain/enums';
import { ToolTable } from './ToolTable';

const meta = {
  title: 'components/ToolTable',
  component: ToolTable,
  args: {
    onClassificationChange: () => {},
    onPolicyChange: () => {},
    tools: [
      {
        id: '0198c000-0000-7000-8000-00000000000b',
        name: 'delete_task',
        description: 'Borra una tarea por su identificador.',
        classification: Classification.Destructive,
        classificationSource: ClassificationSource.Derived,
        policy: Policy.RequireApproval,
        policySource: PolicySource.Proposed,
      },
      {
        id: '0198c000-0000-7000-8000-00000000000c',
        name: 'list_tasks',
        description: 'Lista las tareas de un proyecto.',
        classification: Classification.ReadOnly,
        classificationSource: ClassificationSource.Derived,
        policy: Policy.Allow,
        policySource: PolicySource.Proposed,
      },
    ],
  },
} satisfies Meta<typeof ToolTable>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {};
