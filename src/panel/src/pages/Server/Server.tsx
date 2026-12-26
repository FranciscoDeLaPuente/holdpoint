import { t } from '../../i18n';
import { usePageTitle } from '../../navigation/usePageTitle';

/**
 * Página mínima de un servidor (/servers/:id) hasta la historia 1.2: solo el nombre de la pantalla.
 * @returns El título de la pantalla.
 */
export function Server() {
  const name = t('screen.server');
  usePageTitle(name);
  return <h1>{name}</h1>;
}
