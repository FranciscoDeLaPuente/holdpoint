import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router';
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
 * Pantalla Servidores (/servers): la lista de servidores registrados y el acceso al alta.
 * @returns La pantalla.
 */
export function Servers() {
  const name = t('screen.servers');
  usePageTitle(name);
  const navigate = useNavigate();
  // `always`: sin red, la petición falla y se ve el error, en vez de quedarse cargando.
  const {
    data: servers,
    isError,
    refetch,
  } = useQuery({ queryKey: ['servers'], queryFn: api.servers, networkMode: 'always' });

  const register = <Button onClick={() => void navigate('/servers/new')}>{t('servers.register')}</Button>;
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
    </>
  );
}
