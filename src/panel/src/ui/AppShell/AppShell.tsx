import type { ReactNode } from 'react';
import styles from './AppShell.module.css';

/**
 * Marco de las pantallas con sesión: navegación lateral fija y contenido en <main>.
 * @param props - `nav` es la navegación y `children` el contenido.
 * @returns El marco de la página.
 */
export function AppShell({ nav, children }: { nav: ReactNode; children?: ReactNode }) {
  return (
    <div className={styles.shell}>
      {nav}
      <main className={styles.main}>{children}</main>
    </div>
  );
}
