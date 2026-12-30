import type { Tool } from '../../api/client';
import { Classification, Policy } from '../../domain/enums';
import { t } from '../../i18n';
import { PolicyMark } from '../PolicyMark/PolicyMark';
import tableStyles from '../../ui/table.module.css';
import styles from './ToolTable.module.css';

const classificationText = (classification: Classification) =>
  ({
    [Classification.ReadOnly]: t('classification.1'),
    [Classification.Normal]: t('classification.2'),
    [Classification.Destructive]: t('classification.3'),
    [Classification.Unannotated]: t('classification.4'),
  })[classification];

const policyText = (policy: Policy) =>
  ({
    [Policy.Allow]: t('policy.1'),
    [Policy.Block]: t('policy.2'),
    [Policy.RequireApproval]: t('policy.3'),
  })[policy];

/**
 * Tabla de las herramientas de un servidor, de solo lectura, con su clasificación y su política efectivas.
 * @param props - `tools` son las herramientas a mostrar.
 * @returns La tabla.
 */
export function ToolTable({ tools }: { tools: Tool[] }) {
  return (
    <table className={tableStyles.table}>
      <thead>
        <tr>
          <th scope="col">{t('toolTable.tool')}</th>
          <th scope="col">{t('toolTable.description')}</th>
          <th scope="col">{t('toolTable.classification')}</th>
          <th scope="col">{t('toolTable.policy')}</th>
        </tr>
      </thead>
      <tbody>
        {tools.map((tool) => (
          <tr key={tool.id}>
            <td className={styles.nameCell}>
              <code className={styles.name}>{tool.name}</code>
            </td>
            <td className={styles.description}>{tool.description}</td>
            <td className={styles.nowrap}>{classificationText(tool.classification)}</td>
            <td className={styles.nowrap}>
              <span className={styles.policy}>
                <span>{policyText(tool.policy)}</span>
                <PolicyMark source={tool.policySource} />
              </span>
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
