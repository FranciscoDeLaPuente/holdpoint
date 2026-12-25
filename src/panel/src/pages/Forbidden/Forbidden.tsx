import { Link } from 'react-router';
import { useMe } from '../../api/useMe';
import { t } from '../../i18n';
import { initialScreen } from '../../navigation/screens';
import { usePageTitle } from '../../navigation/usePageTitle';

/**
 * Ruta de otro rol: se muestra dentro del mismo layout, sin cambiar la URL.
 * @returns La pantalla «Sin permiso», con un enlace a la pantalla inicial del rol.
 */
export function Forbidden() {
  const { data: me } = useMe();
  const name = t('forbidden.title');
  usePageTitle(name);
  const home = me ? initialScreen(me.roles) : undefined;
  return (
    <>
      <h1>{name}</h1>
      <p>{t('forbidden.message')}</p>
      {home && <Link to={home.path}>{t('forbidden.goTo', { screen: t(home.textKey) })}</Link>}
    </>
  );
}
