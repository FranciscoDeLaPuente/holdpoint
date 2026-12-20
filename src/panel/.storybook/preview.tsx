import type { Decorator, Preview } from '@storybook/react-vite';
import '../src/styles/tokens.css';
import '../src/styles/base.css';

// Cada historia se pinta dos veces, en modo claro y en oscuro, para no duplicarlas.
const withThemes: Decorator = (Story) => (
  <>
    {(['claro', 'oscuro'] as const).map((tema) => (
      <div
        key={tema}
        data-tema={tema}
        style={{ background: 'var(--fondo)', color: 'var(--texto)', padding: 'var(--espacio-4)' }}
      >
        <Story />
      </div>
    ))}
  </>
);

const preview: Preview = {
  decorators: [withThemes],
  parameters: { layout: 'fullscreen' },
};
export default preview;
