import { t } from '../../i18n';
import { usePageTitle } from '../../navigation/usePageTitle';

/**
 * Página mínima de Sesiones hasta que llegue su épica: solo el nombre de la pantalla.
 * @returns El título de la pantalla.
 */
export function Sessions() {
  const name = t('screen.sessions');
  usePageTitle(name);
  return <h1>{name}</h1>;
}
