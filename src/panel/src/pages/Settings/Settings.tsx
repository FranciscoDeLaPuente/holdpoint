import { t } from '../../i18n';
import { usePageTitle } from '../../navigation/usePageTitle';

/**
 * Página mínima de Ajustes hasta que llegue su épica: solo el nombre de la pantalla.
 * @returns El título de la pantalla.
 */
export function Settings() {
  const name = t('screen.settings');
  usePageTitle(name);
  return <h1>{name}</h1>;
}
