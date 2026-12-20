import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test, vi } from 'vitest';
import { json, problem, renderApp, stubFetch } from '../test/renderApp';
import es from './es.json';

// t() devuelve una marca con la clave: todo texto que se vea sin marca no salió de t().
const state = vi.hoisted(() => ({ used: [] as string[] }));
vi.mock('./index', () => ({
  t: (key: string) => {
    state.used.push(key);
    return `⟦${key}⟧`;
  },
}));

const srcDir = resolve(__dirname, '..');

// Admite claves planas («login.title») o anidadas ({ login: { title } }).
function hasKey(key: string): boolean {
  const texts = es as Record<string, unknown>;
  if (typeof texts[key] === 'string') return true;
  let node: unknown = texts;
  for (const part of key.split('.')) {
    if (node === null || typeof node !== 'object' || !(part in node)) return false;
    node = (node as Record<string, unknown>)[part];
  }
  return typeof node === 'string';
}

function sourceFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const full = join(dir, name);
    if (statSync(full).isDirectory()) return name === 'test' ? [] : sourceFiles(full);
    if (!/\.(ts|tsx)$/.test(name) || /\.(test|stories)\.tsx?$/.test(name) || name.endsWith('.d.ts')) return [];
    return [full];
  });
}

// Datos que llegan de la API (no son textos de la interfaz).
const dataValues = ['Lucía', 'admin'];

function untranslatedTexts(): string[] {
  const found: string[] = [];
  const clean = (text: string) =>
    dataValues.reduce((s, v) => s.split(v).join(''), text.replace(/⟦[^⟧]+⟧/g, '')).replace(/[\s·]/g, '');
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let n = walker.nextNode(); n; n = walker.nextNode()) {
    if (clean(n.textContent ?? '') !== '') found.push(`texto: «${n.textContent}»`);
  }
  for (const el of Array.from(document.body.querySelectorAll('*'))) {
    for (const attr of ['aria-label', 'aria-description', 'placeholder', 'title', 'alt']) {
      const v = el.getAttribute(attr);
      if (v !== null && clean(v) !== '') found.push(`${attr}: «${v}»`);
    }
  }
  if (clean(document.title) !== '') found.push(`título de la pestaña: «${document.title}»`);
  return found;
}

test('AC7_todo_texto_de_la_interfaz_sale_de_t_y_cada_clave_usada_existe', async () => {
  const user = userEvent.setup();
  const me = { username: 'admin', displayName: 'Lucía', roles: [1] };

  // Pantalla Entrar: inicial y con credenciales incorrectas.
  stubFetch(({ method, path }) =>
    method === 'POST' && path === '/api/auth/login'
      ? problem(401, 1, 'invalid_credentials')
      : problem(401, 13, 'unauthenticated'),
  );
  const login = renderApp('/login');
  await waitFor(() => expect(screen.getAllByRole('button').length).toBeGreaterThan(0));
  const inputs = Array.from(login.container.querySelectorAll('input'));
  expect(inputs.length).toBeGreaterThanOrEqual(2);
  await user.type(inputs.find((i) => i.type !== 'password')!, 'admin');
  await user.type(inputs.find((i) => i.type === 'password')!, 'clave-mala');
  const keysBefore = state.used.length;
  await user.click(screen.getAllByRole('button')[0]);
  await waitFor(() => expect(state.used.length).toBeGreaterThan(keysBefore));
  const loginTexts = untranslatedTexts();
  login.unmount();

  // Página tras entrar.
  stubFetch(() => json(200, me));
  renderApp('/');
  await waitFor(() => expect(screen.getByRole('heading', { level: 1 })).toBeTruthy());
  await waitFor(() => expect(state.used.length).toBeGreaterThan(0));
  const homeTexts = untranslatedTexts();

  expect([...loginTexts, ...homeTexts]).toEqual([]);

  // Toda clave usada, al renderizar o escrita en el código, existe en es.json.
  const written = sourceFiles(srcDir).flatMap((file) =>
    Array.from(readFileSync(file, 'utf8').matchAll(/\bt\(\s*(['"`])([^'"`]+)\1/g), (m) => ({
      key: m[2],
      file: relative(srcDir, file),
    })),
  );
  const missing = [
    ...state.used.filter((k) => !hasKey(k)).map((key) => `${key} (renderizada)`),
    ...written.filter(({ key }) => !hasKey(key)).map(({ key, file }) => `${key} (${file})`),
  ];
  expect(missing).toEqual([]);

  // Ningún literal de texto en el JSX de los componentes.
  const literals = sourceFiles(srcDir).flatMap((file) => {
    const code = readFileSync(file, 'utf8');
    return [
      ...Array.from(code.matchAll(/>([^<>{}=;()&|]*[A-Za-zÀ-ÿ¿¡][^<>{}=;()&|]*)<\//g), (m) => m[1].trim()),
      ...Array.from(
        code.matchAll(/\b(?:aria-label|placeholder|title|alt|label)=(["'])([^"']*[A-Za-zÀ-ÿ][^"']*)\1/g),
        (m) => m[2],
      ),
    ].map((text) => `${relative(srcDir, file)}: «${text}»`);
  });
  expect(literals).toEqual([]);
});
