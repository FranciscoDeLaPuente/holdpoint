import type { ReactNode } from 'react';
import styles from './AppShell.module.css';

// Marco de las pantallas con sesión: navegación lateral fija y contenido en <main>.
export function AppShell({ nav, children }: { nav: ReactNode; children?: ReactNode }) {
  return (
    <div className={styles.shell}>
      {nav}
      <main className={styles.main}>{children}</main>
    </div>
  );
}
