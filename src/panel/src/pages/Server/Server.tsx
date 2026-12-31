import { useQuery } from '@tanstack/react-query';
import { useEffect, useRef } from 'react';
import { Link, useParams } from 'react-router';
import { api, ApiError } from '../../api/client';
import { ToolTable } from '../../components/ToolTable/ToolTable';
import { ErrorCode } from '../../domain/enums';
import { t } from '../../i18n';
import { errorText } from '../../i18n/errors';
import { formatDateTime } from '../../i18n/format';
import { screens } from '../../navigation/screens';
import { usePageTitle } from '../../navigation/usePageTitle';
import { Button } from '../../ui/Button/Button';
import { EmptyState } from '../../ui/EmptyState/EmptyState';
import { ErrorState } from '../../ui/ErrorState/ErrorState';
import { MessageDialog } from '../../ui/MessageDialog/MessageDialog';
import { Skeleton } from '../../ui/Skeleton/Skeleton';
import { refreshSummary } from './refreshSummary';
import styles from './Server.module.css';
import { useRefreshServer } from './useRefreshServer';
import { useToolSettings } from './useToolSettings';

/**
 * Pantalla Servidor (/servers/:id): sus datos y sus herramientas con la clasificación y la política efectivas, los
 * selectores que cambian cada una y el botón para volver a leerlas.
 * @returns La pantalla.
 */
export function Server() {
  const title = t('screen.server');
  usePageTitle(title);
  const { id = '' } = useParams();
  // `always`: sin red, la petición falla y se ve el error, en vez de quedarse cargando.
  const {
    data: server,
    dataUpdatedAt,
    error,
    refetch,
  } = useQuery({ queryKey: ['server', id], queryFn: () => api.server(id), networkMode: 'always' });
  const settings = useToolSettings(id, server?.tools, dataUpdatedAt);
  const { refresh, refreshing, result, refreshError, dismiss } = useRefreshServer(
    id,
    settings.reread,
    settings.addRecalculated,
  );
  const refreshButton = useRef<HTMLButtonElement>(null);
  // El botón pierde el foco al desactivarse mientras lee. Tras un fallo se le devuelve, salvo que ya esté en otro sitio.
  useEffect(() => {
    if (refreshError && document.activeElement === document.body) refreshButton.current?.focus();
  }, [refreshError]);
  const isNotFound = (failure: Error | null) =>
    failure instanceof ApiError && failure.status === 404 && failure.code === ErrorCode.ServerNotFound;
  const notFound = isNotFound(error) || isNotFound(refreshError);

  function refreshErrorText(failure: Error, hasCredential: boolean) {
    const { code, reason } = failure instanceof ApiError ? failure : {};
    return errorText(code, reason, hasCredential, true);
  }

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
          <div className={styles.head}>
            <h2 className={styles.name}>{server.name}</h2>
            <Button ref={refreshButton} variant="secondary" disabled={refreshing} onClick={refresh}>
              {t('refresh.button')}
            </Button>
          </div>
          <p className={styles.meta}>
            <code className={styles.url}>{server.url}</code>
            <span>
              {t(server.tools.length === 1 ? 'server.toolsOne' : 'server.toolsMany', { n: server.tools.length })}
            </span>
            <span>{t('server.toolsReadAt', { date: formatDateTime(server.toolsReadAt) })}</span>
            <span>{server.hasCredential ? t('server.hasCredential') : t('server.noCredential')}</span>
          </p>
          {result && (
            <MessageDialog
              title={t('refresh.done')}
              message={refreshSummary(result)}
              closeLabel={t('refresh.close')}
              onClose={() => {
                dismiss();
                settings.dialogClosed();
                // El navegador no lo devuelve: el botón perdió el foco al desactivarse mientras leía.
                refreshButton.current?.focus();
              }}
            />
          )}
          {refreshError && <ErrorState message={refreshErrorText(refreshError, server.hasCredential)} />}
          {server.tools.length === 0 ? (
            <EmptyState message={t('server.noTools')} />
          ) : (
            <ToolTable
              tools={server.tools}
              settings={settings.states}
              onClassificationChange={settings.changeClassification}
              onPolicyChange={settings.changePolicy}
            />
          )}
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
      {/* Siempre presente y fuera de la tabla: lo que aparece en ella se anuncia. */}
      <div role="status" className={styles.announcer}>
        <span key={settings.announcement.id}>{settings.announcement.text}</span>
      </div>
    </>
  );
}
