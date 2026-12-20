import { useId, type InputHTMLAttributes, type Ref } from 'react';
import styles from './TextField.module.css';

type Props = Omit<InputHTMLAttributes<HTMLInputElement>, 'id'> & {
  label: string;
  invalid?: boolean;
  ref?: Ref<HTMLInputElement>;
};

// Campo de texto con su etiqueta asociada (DESIGN.md → campo-texto). No conoce textos: la etiqueta llega por props.
export function TextField({ label, invalid = false, ref, className, ...rest }: Props) {
  const id = useId();
  return (
    <>
      <label htmlFor={id} className={styles.label}>
        {label}
      </label>
      <input
        id={id}
        ref={ref}
        aria-invalid={invalid}
        className={[styles.input, className].filter(Boolean).join(' ')}
        {...rest}
      />
    </>
  );
}
