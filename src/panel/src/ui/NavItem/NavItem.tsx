import type { ReactNode } from 'react';
import { Link } from 'react-router';
import styles from './NavItem.module.css';

/**
 * Elemento de la navegación (DESIGN.md → navegacion-elemento-activo). El texto y el enlace llegan por props.
 * @param props - `href` es el destino, `active` marca la pantalla actual y `children` la etiqueta.
 * @returns El enlace.
 */
export function NavItem({ href, active = false, children }: { href: string; active?: boolean; children: ReactNode }) {
  return (
    <Link to={href} aria-current={active ? 'page' : undefined} className={[styles.item, active && styles.active].filter(Boolean).join(' ')}>
      {children}
    </Link>
  );
}
