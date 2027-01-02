import type { SelectHTMLAttributes } from 'react';
import styles from './Select.module.css';

type Props = SelectHTMLAttributes<HTMLSelectElement> & { label: string };

/**
 * Selector nativo con el estilo de campo-texto (DESIGN.md). No conoce textos: el nombre accesible y las opciones
 * llegan por props.
 * @param props - Atributos de `<select>` más `label`, su nombre accesible (no se pinta).
 * @returns El selector.
 */
export function Select({ label, className, ...rest }: Props) {
  return <select aria-label={label} className={[styles.select, className].filter(Boolean).join(' ')} {...rest} />;
}
