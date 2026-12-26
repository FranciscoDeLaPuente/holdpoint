import type { ButtonHTMLAttributes, Ref } from 'react';
import styles from './Button.module.css';

type Props = ButtonHTMLAttributes<HTMLButtonElement> & {
  variant?: 'primary' | 'secondary' | 'danger';
  ref?: Ref<HTMLButtonElement>;
};

/**
 * Botón (DESIGN.md → boton-principal, boton-secundario y boton-peligro). No conoce textos: la etiqueta llega como hijo.
 * @param props - Atributos de `<button>` más `variant` (`primary` por defecto); `type` es `button` por defecto.
 * @returns El botón.
 */
export function Button({ type = 'button', variant = 'primary', className, ...rest }: Props) {
  const classes = [styles.button, variant !== 'primary' && styles[variant], className].filter(Boolean).join(' ');
  return <button type={type} className={classes} {...rest} />;
}
