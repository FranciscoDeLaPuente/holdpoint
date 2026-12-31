import { render } from '@testing-library/react';
import { composeStories } from '@storybook/react-vite';
import { expect, test, vi } from 'vitest';

// Historias de la spec 1.1.3 (Design Notes): cada estado se pinta en modo claro y en oscuro.
const requiredStories: Record<string, string[]> = {
  './components/ServerForm/ServerForm.stories.tsx': [
    'Empty',
    'Filled',
    'Connecting',
    'ConnectionError',
    'NameTaken',
    'TooLong',
  ],
  './components/ServerTable/ServerTable.stories.tsx': ['Default'],
  './ui/EmptyState/EmptyState.stories.tsx': ['Default'],
  './ui/ErrorState/ErrorState.stories.tsx': ['Default', 'WithRetry'],
  './ui/Skeleton/Skeleton.stories.tsx': ['Default'],
  './ui/ConfirmDialog/ConfirmDialog.stories.tsx': ['Open'],
  './ui/Button/Button.stories.tsx': ['Secondary', 'Danger'],
  './ui/TextField/TextField.stories.tsx': ['WithErrorText'],
};

const storyModules = import.meta.glob('./**/*.stories.tsx', { eager: true }) as Record<string, Record<string, unknown>>;
const previewModules = import.meta.glob('../.storybook/preview.{ts,tsx}', { eager: true }) as Record<
  string,
  { default?: Record<string, unknown> } & Record<string, unknown>
>;

test('AC24_las_historias_de_la_spec_existen_en_claro_y_oscuro', () => {
  const preview = Object.values(previewModules)[0];
  expect(preview, 'falta .storybook/preview.ts(x)').toBeDefined();
  vi.stubGlobal('fetch', vi.fn(() => new Promise<Response>(() => {})));
  for (const [file, states] of Object.entries(requiredStories)) {
    const module = storyModules[file];
    expect(module, `falta ${file}`).toBeDefined();
    const composed = composeStories(module as never, (preview!.default ?? preview) as never) as Record<
      string,
      React.ComponentType
    >;
    for (const state of states) {
      const Story = composed[state];
      expect(Story, `${file} no exporta la historia ${state}`).toBeDefined();
      const { container, unmount } = render(<Story />);
      expect(container.querySelector('[data-tema="claro"]'), `${file} ${state}: sin modo claro`).not.toBeNull();
      expect(container.querySelector('[data-tema="oscuro"]'), `${file} ${state}: sin modo oscuro`).not.toBeNull();
      unmount();
    }
  }
});
