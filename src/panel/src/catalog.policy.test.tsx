import { render } from '@testing-library/react';
import { composeStories } from '@storybook/react-vite';
import { expect, test } from 'vitest';

// Historia 2.1: las historias nuevas, en modo claro y en oscuro.
const requiredStories: Record<string, string[]> = {
  './components/PolicySelect/PolicySelect.stories.tsx': ['Default', 'Saved', 'WithError'],
  './ui/Select/Select.stories.tsx': ['Default'],
  './ui/SavedHint/SavedHint.stories.tsx': ['Default'],
};

const storyModules = import.meta.glob('./{ui,components}/**/*.stories.tsx', { eager: true }) as Record<
  string,
  Record<string, unknown>
>;
const previewModules = import.meta.glob('../.storybook/preview.{ts,tsx}', { eager: true }) as Record<
  string,
  { default?: Record<string, unknown> } & Record<string, unknown>
>;

test('AC7_las_historias_de_PolicySelect_Select_y_SavedHint_existen_en_claro_y_oscuro', () => {
  const preview = Object.values(previewModules)[0];
  expect(preview, 'falta .storybook/preview.ts(x)').toBeDefined();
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
