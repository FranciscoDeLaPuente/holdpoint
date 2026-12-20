import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { expect, test } from 'vitest';

const srcDir = resolve(__dirname, '..');
const tokensPath = resolve(__dirname, 'tokens.css');
const designPath = resolve(
  __dirname,
  '../../../../_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/DESIGN.md',
);

// Paleta y colores semánticos de la cabecera de DESIGN.md.
function designColors() {
  const lines = readFileSync(designPath, 'utf8').split('\n');
  const palette: Record<string, string> = {};
  const semantic: Record<string, string> = {};
  let section = '';
  for (const line of lines) {
    const top = /^([a-z]+):/.exec(line);
    if (top) section = top[1];
    const entry = /^\s+([a-z0-9-]+): '([^']+)'/.exec(line);
    if (!entry) continue;
    if (section === 'palette') palette[entry[1]] = entry[2];
    if (section === 'colors') semantic[entry[1]] = /\{palette\.([a-z0-9-]+)\}/.exec(entry[2])![1];
  }
  return { palette, semantic };
}

function stripComments(css: string) {
  return css.replace(/\/\*[\s\S]*?\*\//g, '');
}

// Contenido del primer bloque que abre `opener` (con llaves equilibradas).
function block(css: string, opener: RegExp): string | null {
  const m = opener.exec(css);
  if (!m) return null;
  let depth = 0;
  const start = css.indexOf('{', m.index);
  for (let i = start; i < css.length; i++) {
    if (css[i] === '{') depth++;
    if (css[i] === '}' && --depth === 0) return css.slice(start + 1, i);
  }
  return null;
}

function cssFiles(dir: string): string[] {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const full = join(dir, name);
    if (statSync(full).isDirectory()) return cssFiles(full);
    return name.endsWith('.css') ? [full] : [];
  });
}

const namedColors =
  'aliceblue|antiquewhite|aqua|aquamarine|azure|beige|bisque|black|blanchedalmond|blue|blueviolet|brown|burlywood|cadetblue|chartreuse|chocolate|coral|cornflowerblue|cornsilk|crimson|cyan|darkblue|darkcyan|darkgoldenrod|darkgray|darkgreen|darkgrey|darkkhaki|darkmagenta|darkolivegreen|darkorange|darkorchid|darkred|darksalmon|darkseagreen|darkslateblue|darkslategray|darkslategrey|darkturquoise|darkviolet|deeppink|deepskyblue|dimgray|dimgrey|dodgerblue|firebrick|floralwhite|forestgreen|fuchsia|gainsboro|ghostwhite|gold|goldenrod|gray|green|greenyellow|grey|honeydew|hotpink|indianred|indigo|ivory|khaki|lavender|lavenderblush|lawngreen|lemonchiffon|lightblue|lightcoral|lightcyan|lightgoldenrodyellow|lightgray|lightgreen|lightgrey|lightpink|lightsalmon|lightseagreen|lightskyblue|lightslategray|lightslategrey|lightsteelblue|lightyellow|lime|limegreen|linen|magenta|maroon|mediumaquamarine|mediumblue|mediumorchid|mediumpurple|mediumseagreen|mediumslateblue|mediumspringgreen|mediumturquoise|mediumvioletred|midnightblue|mintcream|mistyrose|moccasin|navajowhite|navy|oldlace|olive|olivedrab|orange|orangered|orchid|palegoldenrod|palegreen|paleturquoise|palevioletred|papayawhip|peachpuff|peru|pink|plum|powderblue|purple|rebeccapurple|red|rosybrown|royalblue|saddlebrown|salmon|sandybrown|seagreen|seashell|sienna|silver|skyblue|slateblue|slategray|slategrey|snow|springgreen|steelblue|tan|teal|thistle|tomato|turquoise|violet|wheat|white|whitesmoke|yellow|yellowgreen';

// Literales prohibidos en el valor de una declaración.
function literalsIn(value: string): string[] {
  const v = value.replace(/var\([^)]*\)/g, ' ');
  const found: string[] = [];
  for (const m of v.matchAll(/#[0-9a-fA-F]{3,8}\b/g)) found.push(m[0]);
  for (const m of v.matchAll(/\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color)\(/gi)) found.push(m[0]);
  for (const m of v.matchAll(new RegExp(`(?<![\\w-])(?:${namedColors})(?![\\w-])`, 'gi'))) found.push(m[0]);
  for (const m of v.matchAll(/(?<![\w.-])(\d*\.?\d+)(px|rem|em)\b/g)) {
    if (Number(m[1]) === 0) continue;
    if (m[0] === '1px') continue;
    found.push(m[0]);
  }
  return found;
}

test('AC8_los_css_de_ui_components_y_pages_no_usan_literales_ni_paleta_ni_oscuro', () => {
  // Given: tokens.css con las tres capas de DESIGN.md.
  expect(existsSync(tokensPath), 'falta src/styles/tokens.css').toBe(true);
  const tokens = stripComments(readFileSync(tokensPath, 'utf8'));
  const { palette, semantic } = designColors();
  const decl = (css: string, name: string) =>
    new RegExp(`--${name}\\s*:\\s*([^;]+);`).exec(css)?.[1].trim() ?? null;
  const problems: string[] = [];

  for (const [name, value] of Object.entries(palette)) {
    if (decl(tokens, `paleta-${name}`)?.toLowerCase() !== value.toLowerCase())
      problems.push(`--paleta-${name} no vale ${value}`);
  }
  const root = block(tokens, /:root\s*\{/) ?? '';
  const dark = block(tokens, /@media\s*\(\s*prefers-color-scheme\s*:\s*dark\s*\)\s*\{/) ?? '';
  for (const [name, step] of Object.entries(semantic)) {
    if (name.endsWith('-oscuro')) continue;
    if (decl(root, name)?.replace(/\s/g, '') !== `var(--paleta-${step})`)
      problems.push(`--${name} en :root no apunta a --paleta-${step}`);
    const darkStep = semantic[`${name}-oscuro`];
    if (darkStep && decl(dark, name)?.replace(/\s/g, '') !== `var(--paleta-${darkStep})`)
      problems.push(`--${name} en modo oscuro no apunta a --paleta-${darkStep}`);
  }
  // Los temas forzados ([data-tema], para Storybook) repiten los mismos semánticos con los mismos valores.
  const semanticNames = Object.keys(semantic).filter((n) => !n.endsWith('-oscuro'));
  const darkForced = block(tokens, /\[data-tema=["']oscuro["']\]\s*\{/);
  const lightForced = block(tokens, /\[data-tema=["']claro["']\]\s*\{/);
  if (darkForced === null) problems.push('falta el bloque [data-tema="oscuro"]');
  if (lightForced === null) problems.push('falta el bloque [data-tema="claro"]');
  for (const name of semanticNames) {
    const norm = (css: string | null) => (css === null ? null : decl(css, name)?.replace(/\s/g, '') ?? null);
    if (darkForced !== null && norm(darkForced) !== norm(dark))
      problems.push(`--${name} en [data-tema="oscuro"] no coincide con el modo oscuro`);
    if (lightForced !== null && norm(lightForced) !== norm(root))
      problems.push(`--${name} en [data-tema="claro"] no coincide con :root`);
  }
  expect(problems).toEqual([]);

  // When: se comprueban los CSS de ui/, components/ y pages/.
  const files = ['ui', 'components', 'pages'].flatMap((d) => cssFiles(join(srcDir, d)));
  const names = files.map((f) => relative(srcDir, f).split('\\').join('/'));
  expect(names).toEqual(
    expect.arrayContaining([
      'ui/Button/Button.module.css',
      'ui/TextField/TextField.module.css',
      'pages/Login/Login.module.css',
    ]),
  );

  // Then: ninguno usa un literal, ni --paleta-* ni un nombre -oscuro.
  const offenders: string[] = [];
  files.forEach((file, i) => {
    const css = stripComments(readFileSync(file, 'utf8'));
    if (/--paleta-/.test(css)) offenders.push(`${names[i]}: usa --paleta-*`);
    if (/--[\w-]*-oscuro\b/.test(css)) offenders.push(`${names[i]}: usa un nombre -oscuro`);
    for (const m of css.matchAll(/([\w-]+)\s*:\s*([^;{}]+)(?=[;}])/g)) {
      for (const lit of literalsIn(m[2])) offenders.push(`${names[i]}: ${m[1]}: ${lit}`);
    }
  });
  expect(offenders).toEqual([]);
});
