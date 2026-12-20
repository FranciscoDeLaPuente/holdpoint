import { render } from '@testing-library/react';
import { composeStories } from '@storybook/react-vite';
import { expect, test, vi } from 'vitest';

// Historias de la navegación (0.6): cada estado se pinta en modo claro y en oscuro.
const requiredStories: Record<string, string[]> = {
  './ui/AppShell/AppShell.stories.tsx': ['Default'],
  './ui/NavItem/NavItem.stories.tsx': ['Default', 'Active'],
  './components/MainNav/MainNav.stories.tsx': ['Default'],
};

const storyModules = import.meta.glob('./**/*.stories.tsx', { eager: true }) as Record<string, Record<string, unknown>>;
const previewModules = import.meta.glob('../.storybook/preview.{ts,tsx}', { eager: true }) as Record<
  string,
  { default?: Record<string, unknown> } & Record<string, unknown>
>;

test('Catalogo_las_historias_de_la_navegacion_tienen_cada_estado_en_claro_y_oscuro', () => {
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
