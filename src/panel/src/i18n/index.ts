// Textos de la interfaz (NFR-5, AD-16): una clave por texto en es.json.
import es from './es.json';

/**
 * Busca la clave en es.json, plana («login.title») o anidada, y sustituye los {parámetros}.
 * @param key - Clave del texto.
 * @param params - Valores de los `{parámetros}` del texto.
 * @returns El texto con los parámetros sustituidos.
 * @throws Error si la clave no existe en es.json.
 */
export function t(key: string, params?: Record<string, string | number>): string {
  const texts = es as Record<string, unknown>;
  let node: unknown = texts[key];
  if (typeof node !== 'string') {
    node = texts;
    for (const part of key.split('.')) {
      node = node !== null && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined;
    }
  }
  if (typeof node !== 'string') throw new Error(`Falta el texto «${key}» en es.json`);
  return node.replace(/\{(\w+)\}/g, (whole, name: string) => (name in (params ?? {}) ? String(params![name]) : whole));
}
