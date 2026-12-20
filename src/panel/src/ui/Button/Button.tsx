import type { ButtonHTMLAttributes } from 'react';
import styles from './Button.module.css';

// Botón principal (DESIGN.md → boton-principal). No conoce textos: la etiqueta llega como hijo.
export function Button({ type = 'button', className, ...rest }: ButtonHTMLAttributes<HTMLButtonElement>) {
  return <button type={type} className={[styles.button, className].filter(Boolean).join(' ')} {...rest} />;
}
