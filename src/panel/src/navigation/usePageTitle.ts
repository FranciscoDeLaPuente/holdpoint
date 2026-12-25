import { useEffect } from 'react';
import { t } from '../i18n';

/**
 * Título de la pestaña: «{Pantalla} · Holdpoint».
 * @param screenName - Nombre de la pantalla.
 */
export function usePageTitle(screenName: string) {
  useEffect(() => {
    document.title = t('app.pageTitle', { screen: screenName });
  }, [screenName]);
}
