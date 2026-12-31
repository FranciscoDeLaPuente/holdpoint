import { useEffect, useId, useRef } from 'react';
import { Button } from '../Button/Button';
import dialogStyles from '../dialog.module.css';
import styles from './ConfirmDialog.module.css';

/** Propiedades del diálogo de confirmación. */
export type ConfirmDialogProps = {
  /** Si está abierto. */
  open: boolean;
  /** Título, que es el nombre accesible del diálogo. */
  title: string;
  /** Lo que se avisa. */
  message: string;
  /** Texto del botón que no hace nada; recibe el foco al abrir. */
  cancelLabel: string;
  /** Texto del botón que confirma. */
  confirmLabel: string;
  /** Se llama con el botón de cancelar o con `Esc`. */
  onCancel: () => void;
  /** Se llama con el botón de confirmar. */
  onConfirm: () => void;
};

/**
 * Diálogo modal de confirmación sobre `<dialog>` nativo.
 * @param props - Textos, si está abierto y lo que hace cada botón; `Esc` es cancelar.
 * @returns El diálogo.
 */
export function ConfirmDialog({ open, title, message, cancelLabel, confirmLabel, onCancel, onConfirm }: ConfirmDialogProps) {
  const ref = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  const messageId = useId();

  useEffect(() => {
    const dialog = ref.current!;
    if (open && !dialog.open) dialog.showModal();
    else if (!open && dialog.open) dialog.close();
  }, [open]);

  return (
    <dialog
      ref={ref}
      className={dialogStyles.dialog}
      aria-labelledby={titleId}
      aria-describedby={messageId}
      onCancel={(event) => {
        // Quien lo abre decide cuándo se cierra.
        event.preventDefault();
        onCancel();
      }}
      // El navegador puede cerrarlo sin dejarse cancelar (segundo `Esc`): cuenta como cancelar.
      onClose={() => {
        if (open) onCancel();
      }}
    >
      <h2 id={titleId} className={dialogStyles.title}>
        {title}
      </h2>
      <p id={messageId}>{message}</p>
      {/* El de cancelar va primero: showModal() pone el foco en el primer control. */}
      <div className={styles.actions}>
        <Button onClick={onCancel}>
          {cancelLabel}
        </Button>
        <Button variant="danger" onClick={onConfirm}>
          {confirmLabel}
        </Button>
      </div>
    </dialog>
  );
}
