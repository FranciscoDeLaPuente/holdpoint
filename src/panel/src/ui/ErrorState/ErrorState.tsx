import { Button } from '../Button/Button';
import styles from './ErrorState.module.css';

/**
 * Aviso de error: al cargar (con «Reintentar») o en un formulario (sin botón).
 * @param props - `message` es el texto; con `retryLabel` y `onRetry` hay botón.
 * @returns El aviso.
 */
export function ErrorState({ message, retryLabel, onRetry }: { message: string; retryLabel?: string; onRetry?: () => void }) {
  return (
    <div className={styles.error} role="alert">
      <span>{message}</span>
      {retryLabel !== undefined && onRetry && (
        <Button variant="secondary" onClick={onRetry}>
          {retryLabel}
        </Button>
      )}
    </div>
  );
}
