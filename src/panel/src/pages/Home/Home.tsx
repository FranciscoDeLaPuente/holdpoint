import { useEffect } from 'react';
import { useMe } from '../../api/useMe';
import { t } from '../../i18n';
import { errorText } from '../../i18n/errors';

// Página provisional tras entrar; la historia 0.6 la sustituye por la pantalla inicial del rol.
export function Home() {
  const { data: me, isError } = useMe();

  useEffect(() => {
    document.title = t('app.name');
  }, []);

  if (isError) {
    // El 401 con Unauthenticated ya redirige a /login; esto es cualquier otro fallo.
    return (
      <main>
        <h1>{t('app.name')}</h1>
        <p role="alert">{errorText(undefined)}</p>
      </main>
    );
  }
  if (!me) return null;
  return (
    <main>
      <h1>{t('app.name')}</h1>
      <p>{t('home.signedInAs', { displayName: me.displayName })}</p>
    </main>
  );
}
