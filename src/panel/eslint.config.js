import babelParser from '@babel/eslint-parser';
import jsdoc from 'eslint-plugin-jsdoc';

// Regla de capas de AD-23: ui/ <- components/ <- pages/. Solo se importa hacia abajo.
const capa = (message, group) => ({ 'no-restricted-imports': ['error', { patterns: [{ group, message }] }] });

export default [
  { ignores: ['dist/**', 'storybook-static/**', 'node_modules/**'] },
  {
    files: ['**/*.{ts,tsx}'],
    languageOptions: {
      parser: babelParser,
      parserOptions: {
        requireConfigFile: false,
        sourceType: 'module',
        babelOptions: { presets: ['@babel/preset-typescript', '@babel/preset-react'] },
      },
    },
  },
  {
    files: ['src/ui/**'],
    rules: capa('ui/ no importa de components/, pages/, i18n/ ni de domain/ (AD-23).', [
      '**/components',
      '**/components/**',
      '**/pages',
      '**/pages/**',
      '**/api',
      '**/api/**',
      '**/i18n',
      '**/i18n/**',
      '**/domain',
      '**/domain/**',
    ]),
  },
  {
    files: ['src/components/**'],
    rules: capa('components/ no importa de pages/ (AD-23).', ['**/pages', '**/pages/**']),
  },
  {
    // TSDoc en lo exportado (norma de documentación). enums.ts es generado; las historias y las pruebas no se documentan.
    files: ['src/**/*.{ts,tsx}'],
    ignores: ['src/domain/enums.ts', '**/*.stories.tsx', '**/*.test.ts', '**/*.test.tsx'],
    plugins: { jsdoc },
    rules: {
      'jsdoc/require-jsdoc': [
        'error',
        {
          publicOnly: true,
          require: { FunctionDeclaration: true, ArrowFunctionExpression: true, ClassDeclaration: true, MethodDefinition: true },
        },
      ],
    },
  },
];
