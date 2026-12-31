import { useEffect, useId, useRef } from 'react';
import { Button } from '../Button/Button';
import dialogStyles from '../dialog.module.css';
import styles from './MessageDialog.module.css';

/** Propiedades del diálogo con mensaje. */
export type MessageDialogProps = {
  /** Título, que es el nombre accesible del diálogo. */
  title: string;
  /** Lo que se comunica. */
  message: string;
  /** Texto del botón que lo cierra; recibe el foco al abrir. */
  closeLabel: string;
  /** Se llama con el diálogo ya cerrado, por el botón o por `Esc`. Quien lo abre deja de pintarlo. */
  onClose: () => void;
};

/**
 * Diálogo modal con un mensaje y un botón, sobre `<dialog>` nativo: se abre al montarse.
 * Un clic en el fondo no lo cierra.
 * @param props - Textos y lo que se hace al cerrarlo.
 * @returns El diálogo.
 */
export function MessageDialog({ title, message, closeLabel, onClose }: MessageDialogProps) {
  const ref = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  const messageId = useId();

  useEffect(() => {
    const dialog = ref.current!;
    // En desarrollo, StrictMode repite el efecto con el diálogo ya abierto.
    if (!dialog.open) dialog.showModal();
  }, []);

  return (
    // El botón y `Esc` acaban los dos en `close`: al llegar a onClose, la página ya puede recibir el foco.
    <dialog
      ref={ref}
      className={dialogStyles.dialog}
      aria-labelledby={titleId}
      aria-describedby={messageId}
      onClose={onClose}
    >
      <h2 id={titleId} className={dialogStyles.title}>
        {title}
      </h2>
      <p id={messageId}>{message}</p>
      <div className={styles.actions}>
        <Button onClick={() => ref.current!.close()}>{closeLabel}</Button>
      </div>
    </dialog>
  );
}
