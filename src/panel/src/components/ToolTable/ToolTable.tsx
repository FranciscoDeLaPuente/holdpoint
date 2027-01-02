import type { Tool } from '../../api/client';
import type { Classification, Policy } from '../../domain/enums';
import { t } from '../../i18n';
import { ClassificationSelect } from '../ClassificationSelect/ClassificationSelect';
import { PolicySelect } from '../PolicySelect/PolicySelect';
import tableStyles from '../../ui/table.module.css';
import styles from './ToolTable.module.css';

/** Lo que un selector muestra además de la herramienta: lo elegido sin responder, el aviso y el error. */
export type SelectorState<T> = { choice?: T; saved?: boolean; error?: string };

type Props = {
  tools: Tool[];
  settings?: Record<
    string,
    { classification?: SelectorState<Classification>; policy?: SelectorState<Policy>; recalculated?: Policy }
  >;
  onClassificationChange: (toolId: string, classification: Classification) => void;
  onPolicyChange: (toolId: string, policy: Policy) => void;
};

/**
 * Tabla de las herramientas de un servidor con su clasificación y su política efectivas; cada una se cambia en su
 * celda.
 * @param props - `tools` son las herramientas a mostrar; `settings`, lo que los selectores muestran además y la
 * política recalculada que hay que avisar, por id de herramienta; `onClassificationChange` y `onPolicyChange` reciben
 * lo elegido.
 * @returns La tabla.
 */
export function ToolTable({ tools, settings = {}, onClassificationChange, onPolicyChange }: Props) {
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
            <td className={styles.nowrap}>
              <ClassificationSelect
                toolName={tool.name}
                classification={settings[tool.id]?.classification?.choice ?? tool.classification}
                source={tool.classificationSource}
                saved={settings[tool.id]?.classification?.saved}
                error={settings[tool.id]?.classification?.error}
                onChange={(classification) => onClassificationChange(tool.id, classification)}
              />
            </td>
            <td className={styles.nowrap}>
              <PolicySelect
                toolName={tool.name}
                policy={settings[tool.id]?.policy?.choice ?? tool.policy}
                source={tool.policySource}
                saved={settings[tool.id]?.policy?.saved}
                error={settings[tool.id]?.policy?.error}
                recalculated={settings[tool.id]?.recalculated}
                onChange={(policy) => onPolicyChange(tool.id, policy)}
              />
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
