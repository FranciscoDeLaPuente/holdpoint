import { useQueryClient } from '@tanstack/react-query';
import { useLocation, useNavigate } from 'react-router';
import { api } from '../../api/client';
import { useMe } from '../../api/useMe';
import { t } from '../../i18n';
import { visibleScreens } from '../../navigation/screens';
import { Button } from '../../ui/Button/Button';
import { NavItem } from '../../ui/NavItem/NavItem';
import styles from './MainNav.module.css';

const roleText = (role: number) => ({ 1: t('role.1'), 2: t('role.2'), 3: t('role.3') })[role] ?? '';

/**
 * Navegación lateral: pantallas de los roles del usuario, su nombre, sus roles y «Salir».
 * @returns El elemento `<nav>`.
 */
export function MainNav() {
  const { data: me } = useMe();
  const { pathname } = useLocation();
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  async function signOut() {
    try {
      await api.logout();
    } catch {
      // Si el logout falla se va igualmente a /login, como pide la spec.
    }
    await navigate('/login', { replace: true });
    queryClient.clear();
  }

  return (
    <nav aria-label={t('nav.label')} className={styles.nav}>
      {me && (
        <>
          <ul className={styles.list}>
            {visibleScreens(me.roles).map((screen) => (
              <li key={screen.path}>
                <NavItem href={screen.path} active={pathname === screen.path || pathname.startsWith(`${screen.path}/`)}>
                  {t(screen.textKey)}
                </NavItem>
              </li>
            ))}
          </ul>
          <div className={styles.user}>
            <span className={styles.name}>{me.displayName}</span>
            <span className={styles.roles}>
              {[...me.roles]
                .sort((a, b) => a - b)
                .map(roleText)
                .join(' · ')}
            </span>
            <Button onClick={() => void signOut()}>{t('nav.signOut')}</Button>
          </div>
        </>
      )}
    </nav>
  );
}
