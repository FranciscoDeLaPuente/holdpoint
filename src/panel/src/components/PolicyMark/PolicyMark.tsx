import { PolicySource } from '../../domain/enums';
import { t } from '../../i18n';
import styles from './PolicyMark.module.css';

/**
 * Marca «Propuesta» o «Manual» que acompaña a una política (FR-7).
 * @param props - `source` es el origen de la política.
 * @returns La marca.
 */
export function PolicyMark({ source }: { source: PolicySource }) {
  const text = { [PolicySource.Proposed]: t('policySource.1'), [PolicySource.Manual]: t('policySource.2') }[source];
  return <span className={styles.mark}>{text}</span>;
}
