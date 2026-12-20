import { existsSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { render } from '@testing-library/react';
import { composeStories } from '@storybook/react-vite';
import { ESLint } from 'eslint';
import { expect, test, vi } from 'vitest';

const panelDir = resolve(__dirname, '..');
const ciPath = resolve(__dirname, '../../../.github/workflows/ci.yml');
const storybookMain = ['main.ts', 'main.js'].map((f) => resolve(panelDir, '.storybook', f)).find(existsSync);

// Estados de cada pieza (Design Notes de la spec), con el nombre de su historia exportada.
const requiredStories: Record<string, string[]> = {
  './ui/Button/Button.stories.tsx': ['Default', 'Disabled', 'Focused'],
  './ui/TextField/TextField.stories.tsx': ['Default', 'WithError', 'Disabled'],
  './pages/Login/Login.stories.tsx': ['Initial', 'Submitting', 'InvalidCredentials', 'GenericError'],
};

const storyModules = import.meta.glob('./**/*.stories.tsx', { eager: true }) as Record<string, Record<string, unknown>>;
const previewModules = import.meta.glob('../.storybook/preview.{ts,tsx}', { eager: true }) as Record<
  string,
  { default?: Record<string, unknown> } & Record<string, unknown>
>;

async function restrictedImportErrors(eslint: ESLint, file: string, from: string) {
  const code = `import Thing from '${from}';\nexport const used = Thing;\n`;
  const [result] = await eslint.lintText(code, { filePath: resolve(panelDir, file) });
  return result.messages.filter((m) => m.ruleId === 'no-restricted-imports').length;
}

test('AC9_storybook_tiene_cada_estado_en_claro_y_oscuro_con_a11y_y_eslint_aplica_la_regla_de_capas', async () => {
  // La CI compila Storybook.
  const ci = readFileSync(ciPath, 'utf8');
  expect(ci, 'la CI no compila Storybook').toMatch(/npm run build-storybook/);

  // Complemento de accesibilidad.
  expect(storybookMain, 'falta .storybook/main.ts').toBeDefined();
  expect(readFileSync(storybookMain!, 'utf8')).toContain('@storybook/addon-a11y');

  // Cada estado tiene su historia, y se pinta en modo claro y en oscuro.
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

  // ESLint aplica la regla de capas (AD-23): solo se importa hacia abajo.
  const eslint = new ESLint({ cwd: panelDir });
  expect(await restrictedImportErrors(eslint, 'src/ui/Button/Layer.tsx', '../../components/Thing/Thing')).toBeGreaterThan(0);
  expect(await restrictedImportErrors(eslint, 'src/ui/Button/Layer.tsx', '../../pages/Login/Login')).toBeGreaterThan(0);
  expect(await restrictedImportErrors(eslint, 'src/components/Thing/Layer.tsx', '../../pages/Login/Login')).toBeGreaterThan(0);
  expect(await restrictedImportErrors(eslint, 'src/ui/Button/Layer.tsx', '../../i18n')).toBeGreaterThan(0);
  expect(await restrictedImportErrors(eslint, 'src/ui/Button/Layer.tsx', '../../domain/enums')).toBeGreaterThan(0);
  expect(await restrictedImportErrors(eslint, 'src/ui/Button/Layer.tsx', '../../api/client')).toBeGreaterThan(0);
  expect(await restrictedImportErrors(eslint, 'src/pages/Login/Layer.tsx', '../../ui/Button/Button')).toBe(0);
});
