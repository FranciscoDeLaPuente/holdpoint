import styles from './SavedHint.module.css';

/**
 * Aviso de guardado junto a un control. La región `role="status"` existe siempre, para que se anuncie lo que
 * aparezca en ella.
 * @param props - `text` es el aviso; vacío cuando no hay nada que decir.
 * @returns La región.
 */
export function SavedHint({ text }: { text: string }) {
  return (
    <span role="status" className={styles.hint}>
      {text}
    </span>
  );
}
