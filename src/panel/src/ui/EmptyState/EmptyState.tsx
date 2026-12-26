import type { ReactNode } from 'react';
import styles from './EmptyState.module.css';

/**
 * Estado vacío de una pantalla. No conoce textos: llegan por props.
 * @param props - `message` es el texto y `action`, lo que se puede hacer (un botón).
 * @returns El estado vacío.
 */
export function EmptyState({ message, action }: { message: string; action?: ReactNode }) {
  return (
    <div className={styles.empty}>
      <p className={styles.message}>{message}</p>
      {action}
    </div>
  );
}
