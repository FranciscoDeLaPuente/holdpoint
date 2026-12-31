import styles from './Skeleton.module.css';

/**
 * Filas esqueleto mientras carga una lista.
 * @param props - `label` es el nombre accesible y `rows`, el número de filas.
 * @returns Las filas esqueleto.
 */
export function Skeleton({ label, rows = 3 }: { label: string; rows?: number }) {
  return (
    <div className={styles.skeleton} role="status" aria-label={label}>
      {Array.from({ length: rows }, (_, row) => (
        <div key={row} className={styles.row} aria-hidden="true" />
      ))}
    </div>
  );
}
