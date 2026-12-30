import { Link } from 'react-router';
import type { ServerSummary } from '../../api/client';
import { t } from '../../i18n';
import { formatDateTime } from '../../i18n/format';
import tableStyles from '../../ui/table.module.css';
import styles from './ServerTable.module.css';

/**
 * Tabla de los servidores registrados; el nombre enlaza a la pantalla del servidor.
 * @param props - `servers` son los servidores a mostrar.
 * @returns La tabla.
 */
export function ServerTable({ servers }: { servers: ServerSummary[] }) {
  return (
    <table className={tableStyles.table}>
      <thead>
        <tr>
          <th scope="col">{t('servers.name')}</th>
          <th scope="col">{t('servers.url')}</th>
          <th scope="col">{t('servers.tools')}</th>
          <th scope="col">{t('servers.toolsReadAt')}</th>
        </tr>
      </thead>
      <tbody>
        {servers.map((server) => (
          <tr key={server.id}>
            <td>
              <Link to={`/servers/${server.id}`} className={styles.link}>
                {server.name}
              </Link>
            </td>
            <td>
              <code className={styles.url}>{server.url}</code>
            </td>
            <td>{server.toolCount}</td>
            <td>{formatDateTime(server.toolsReadAt)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
