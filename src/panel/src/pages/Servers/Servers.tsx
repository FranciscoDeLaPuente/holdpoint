import { t } from '../../i18n';
import { usePageTitle } from '../../navigation/usePageTitle';

/**
 * Página mínima de Servidores hasta que llegue su épica: solo el nombre de la pantalla.
 * @returns El título de la pantalla.
 */
export function Servers() {
  const name = t('screen.servers');
  usePageTitle(name);
  return <h1>{name}</h1>;
}
