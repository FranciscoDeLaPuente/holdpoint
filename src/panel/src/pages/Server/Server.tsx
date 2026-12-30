import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from 'react-router';
import { api, ApiError } from '../../api/client';
import { ToolTable } from '../../components/ToolTable/ToolTable';
import { ErrorCode } from '../../domain/enums';
import { t } from '../../i18n';
import { errorText } from '../../i18n/errors';
import { screens } from '../../navigation/screens';
import { usePageTitle } from '../../navigation/usePageTitle';
import { EmptyState } from '../../ui/EmptyState/EmptyState';
import { ErrorState } from '../../ui/ErrorState/ErrorState';
import { Skeleton } from '../../ui/Skeleton/Skeleton';
import styles from './Server.module.css';

/**
 * Pantalla Servidor (/servers/:id): sus datos y sus herramientas con la clasificación y la política efectivas.
 * @returns La pantalla.
 */
export function Server() {
  const title = t('screen.server');
  usePageTitle(title);
  const { id = '' } = useParams();
  // `always`: sin red, la petición falla y se ve el error, en vez de quedarse cargando.
  const {
    data: server,
    error,
    refetch,
  } = useQuery({ queryKey: ['server', id], queryFn: () => api.server(id), networkMode: 'always' });
  const notFound = error instanceof ApiError && error.status === 404 && error.code === ErrorCode.ServerNotFound;

  function content() {
    if (notFound) {
      return (
        <EmptyState
          message={t('server.notFound')}
          action={<Link to={screens.servers.path} className={styles.link}>{t('forbidden.goTo', { screen: t(screens.servers.textKey) })}</Link>}
        />
      );
    }
    // Con el servidor ya cargado, un refresco fallido no lo quita.
    if (server) {
      return (
        <>
          <h2 className={styles.name}>{server.name}</h2>
          <p className={styles.meta}>
            <code className={styles.url}>{server.url}</code>
            <span>{server.hasCredential ? t('server.hasCredential') : t('server.noCredential')}</span>
          </p>
          {server.tools.length === 0 ? <EmptyState message={t('server.noTools')} /> : <ToolTable tools={server.tools} />}
        </>
      );
    }
    if (error) {
      return <ErrorState message={errorText(undefined)} retryLabel={t('servers.retry')} onRetry={() => void refetch()} />;
    }
    return <Skeleton label={t('servers.loading')} />;
  }

  return (
    <>
      <h1 className={styles.title}>{title}</h1>
      {content()}
    </>
  );
}
