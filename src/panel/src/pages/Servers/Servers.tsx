import { useCallback, useEffect, useRef } from 'react';
import { useQuery } from '@tanstack/react-query';
import { useNavigate, useOutlet } from 'react-router';
import { api } from '../../api/client';
import { ServerTable } from '../../components/ServerTable/ServerTable';
import { t } from '../../i18n';
import { errorText } from '../../i18n/errors';
import { usePageTitle } from '../../navigation/usePageTitle';
import { Button } from '../../ui/Button/Button';
import { EmptyState } from '../../ui/EmptyState/EmptyState';
import { ErrorState } from '../../ui/ErrorState/ErrorState';
import { Skeleton } from '../../ui/Skeleton/Skeleton';
import styles from './Servers.module.css';

/**
 * Pantalla Servidores (/servers): la lista de servidores registrados y, encima, el alta (/servers/new).
 * @returns La pantalla.
 */
export function Servers() {
  const name = t('screen.servers');
  // El alta es la ruta hija. El título de la pestaña se decide aquí, para las dos.
  const dialog = useOutlet();
  const signingUp = dialog !== null;
  usePageTitle(signingUp ? t('screen.serverNew') : name);
  const navigate = useNavigate();
  // `always`: sin red, la petición falla y se ve el error, en vez de quedarse cargando.
  const {
    data: servers,
    isError,
    refetch,
  } = useQuery({ queryKey: ['servers'], queryFn: api.servers, networkMode: 'always' });

  // «Registrar servidor» cambia de sitio entre la cabecera y el estado vacío: si tenía el foco, lo conserva.
  const registerButton = useRef<HTMLButtonElement>(null);
  const hadFocus = useRef(false);
  const registerRef = useCallback((button: HTMLButtonElement) => {
    registerButton.current = button;
    if (hadFocus.current) button.focus();
    return () => {
      hadFocus.current = document.activeElement === button;
    };
  }, []);

  // Al cerrarse el alta sin registrar (si se registra, esta pantalla se desmonta), el foco vuelve al botón, también
  // con enlace directo, y la lista se vuelve a pedir: el servidor puede existir ya.
  const wasSigningUp = useRef(false);
  useEffect(() => {
    if (wasSigningUp.current && !signingUp) {
      registerButton.current?.focus();
      void refetch();
    }
    wasSigningUp.current = signingUp;
  }, [signingUp, refetch]);

  const register = (
    <Button ref={registerRef} onClick={() => void navigate('/servers/new')}>
      {t('servers.register')}
    </Button>
  );
  const empty = servers?.length === 0;

  function content() {
    // Con la lista ya cargada, un refresco fallido no la quita.
    if (empty) return <EmptyState message={t('servers.empty')} action={register} />;
    if (servers) return <ServerTable servers={servers} />;
    if (isError) {
      return <ErrorState message={errorText(undefined)} retryLabel={t('servers.retry')} onRetry={() => void refetch()} />;
    }
    return <Skeleton label={t('servers.loading')} />;
  }

  return (
    <>
      <div className={styles.head}>
        <h1 className={styles.title}>{name}</h1>
        {/* En el estado vacío el botón va con su mensaje. */}
        {!empty && register}
      </div>
      {content()}
      {dialog}
    </>
  );
}
