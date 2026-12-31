import { render, within } from '@testing-library/react';
import { composeStories } from '@storybook/react-vite';
import { expect, test } from 'vitest';

// Historia 2.2: las historias de ClassificationSelect, en modo claro y en oscuro.
const file = './components/ClassificationSelect/ClassificationSelect.stories.tsx';

const storyModules = import.meta.glob('./components/**/*.stories.tsx', { eager: true }) as Record<
  string,
  Record<string, unknown>
>;
const previewModules = import.meta.glob('../.storybook/preview.{ts,tsx}', { eager: true }) as Record<
  string,
  { default?: Record<string, unknown> } & Record<string, unknown>
>;

test('AC8_las_historias_de_ClassificationSelect_existen_en_claro_y_oscuro_y_Saved_lleva_Manual', () => {
  const preview = Object.values(previewModules)[0];
  expect(preview, 'falta .storybook/preview.ts(x)').toBeDefined();
  const module = storyModules[file];
  expect(module, `falta ${file}`).toBeDefined();
  const composed = composeStories(module as never, (preview!.default ?? preview) as never) as Record<
    string,
    React.ComponentType
  >;
  for (const state of ['Default', 'Saved', 'WithError']) {
    const Story = composed[state];
    expect(Story, `${file} no exporta la historia ${state}`).toBeDefined();
    const { container, unmount } = render(<Story />);
    for (const theme of ['claro', 'oscuro']) {
      const themed = container.querySelector<HTMLElement>(`[data-tema="${theme}"]`);
      expect(themed, `${file} ${state}: sin modo ${theme}`).not.toBeNull();
      if (state === 'Saved') expect(within(themed!).getByText('Manual')).toBeTruthy();
    }
    unmount();
  }
});
