import { useId, useLayoutEffect, useRef, type ReactNode } from 'react';
import dialogStyles from '../dialog.module.css';
import styles from './FormDialog.module.css';

/** Propiedades del diálogo con formulario. */
export type FormDialogProps = {
  /** Título, que es el nombre accesible del diálogo. */
  title: string;
  /** El formulario; showModal() pone el foco en su primer control. */
  children: ReactNode;
  /** Se llama con `Esc` o si el navegador lo cierra. Quien lo abre decide si deja de pintarlo. */
  onCancel: () => void;
  /** Se llama tras volver a abrirlo porque el navegador lo cerró: lo que iba encima ha quedado debajo. */
  onReopen?: () => void;
};

/**
 * Diálogo modal con un formulario sobre `<dialog>` nativo: está abierto mientras esté montado.
 * Un clic en el fondo no lo cierra.
 * @param props - Título, contenido y manejadores.
 * @returns El diálogo.
 */
export function FormDialog({ title, children, onCancel, onReopen }: FormDialogProps) {
  const ref = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  const unmounting = useRef(false);

  // Efecto de diseño: se cierra antes de salir del documento y antes de que quien lo abrió mueva el foco,
  // que con un modal abierto no puede salir de él.
  useLayoutEffect(() => {
    const dialog = ref.current!;
    unmounting.current = false;
    dialog.showModal();
    return () => {
      unmounting.current = true;
      dialog.close();
    };
  }, []);

  return (
    <dialog
      ref={ref}
      className={`${dialogStyles.dialog} ${styles.form}`}
      aria-labelledby={titleId}
      // React hace subir `cancel` y `close` de un diálogo anidado: solo se atienden los propios.
      onCancel={(event) => {
        if (event.target !== event.currentTarget) return;
        event.preventDefault();
        onCancel();
      }}
      // El navegador puede cerrarlo sin dejarse cancelar (segundo `Esc`): vuelve a abrirse y cuenta como cancelar.
      onClose={(event) => {
        const dialog = event.currentTarget;
        // En desarrollo, StrictMode cierra y reabre: el `close` llega con el diálogo ya abierto.
        if (event.target !== dialog || unmounting.current || dialog.open) return;
        dialog.showModal();
        onReopen?.();
        onCancel();
      }}
    >
      <h2 id={titleId} className={dialogStyles.title}>
        {title}
      </h2>
      <div className={styles.content}>{children}</div>
    </dialog>
  );
}
