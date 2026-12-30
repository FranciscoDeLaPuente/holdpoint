import { useId, type InputHTMLAttributes, type Ref } from 'react';
import styles from './TextField.module.css';

type Props = Omit<InputHTMLAttributes<HTMLInputElement>, 'id'> & {
  label: string;
  invalid?: boolean;
  error?: string;
  hint?: string;
  ref?: Ref<HTMLInputElement>;
};

/**
 * Campo de texto con su etiqueta asociada (DESIGN.md → campo-texto). No conoce textos: la etiqueta llega por props.
 * @param props - Atributos de `<input>` más `label`, `invalid`, `error` (texto bajo el campo, que además lo marca
 * inválido), `hint` (ayuda bajo el campo; el error ocupa su sitio) y `ref`.
 * @returns La etiqueta, el campo y su error o su ayuda.
 */
export function TextField({ label, invalid = false, error, hint, ref, className, ...rest }: Props) {
  const id = useId();
  const errorId = error === undefined ? undefined : `${id}-error`;
  const hintId = error === undefined && hint !== undefined ? `${id}-hint` : undefined;
  return (
    <>
      <label htmlFor={id} className={styles.label}>
        {label}
      </label>
      <input
        id={id}
        ref={ref}
        aria-invalid={invalid || error !== undefined}
        aria-describedby={errorId ?? hintId}
        className={[styles.input, className].filter(Boolean).join(' ')}
        {...rest}
      />
      {error !== undefined && (
        <span id={errorId} className={styles.error}>
          {error}
        </span>
      )}
      {hintId !== undefined && (
        <span id={hintId} className={styles.hint}>
          {hint}
        </span>
      )}
    </>
  );
}
