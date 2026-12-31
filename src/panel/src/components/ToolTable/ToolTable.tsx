import type { Tool } from '../../api/client';
import { Classification, type Policy } from '../../domain/enums';
import { t } from '../../i18n';
import { PolicySelect } from '../PolicySelect/PolicySelect';
import tableStyles from '../../ui/table.module.css';
import styles from './ToolTable.module.css';

const classificationText = (classification: Classification) =>
  ({
    [Classification.ReadOnly]: t('classification.1'),
    [Classification.Normal]: t('classification.2'),
    [Classification.Destructive]: t('classification.3'),
    [Classification.Unannotated]: t('classification.4'),
  })[classification];

type Props = {
  tools: Tool[];
  policies?: Record<string, { choice?: Policy; saved?: boolean; error?: string }>;
  onPolicyChange: (toolId: string, policy: Policy) => void;
};

/**
 * Tabla de las herramientas de un servidor con su clasificación y su política efectivas; la política se cambia en
 * su celda.
 * @param props - `tools` son las herramientas a mostrar; `policies`, lo que cada selector muestra además, por id de
 * herramienta; `onPolicyChange` recibe la política elegida.
 * @returns La tabla.
 */
export function ToolTable({ tools, policies = {}, onPolicyChange }: Props) {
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
              <PolicySelect
                toolName={tool.name}
                policy={policies[tool.id]?.choice ?? tool.policy}
                source={tool.policySource}
                saved={policies[tool.id]?.saved}
                error={policies[tool.id]?.error}
                onChange={(policy) => onPolicyChange(tool.id, policy)}
              />
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
