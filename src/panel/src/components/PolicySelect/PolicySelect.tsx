import { useId } from 'react';
import { Policy, type PolicySource } from '../../domain/enums';
import { t } from '../../i18n';
import { policyText } from '../../i18n/policy';
import { SavedHint } from '../../ui/SavedHint/SavedHint';
import { Select } from '../../ui/Select/Select';
import { PolicyMark } from '../PolicyMark/PolicyMark';
import errorStyles from '../../ui/settingError.module.css';
import styles from './PolicySelect.module.css';

type Props = {
  toolName: string;
  policy: Policy;
  source: PolicySource;
  saved?: boolean;
  error?: string;
  recalculated?: Policy;
  onChange: (policy: Policy) => void;
};

/**
 * Selector de la política de una herramienta, con su marca, el aviso de guardado, el error y el de recálculo. Nunca se
 * desactiva: así no pierde el foco.
 * @param props - `toolName` da nombre al selector; `policy` es la opción elegida y `source` el origen de la
 * política; `saved` muestra «Guardado»; `error` es el texto del último fallo; `recalculated`, la política propuesta
 * que acaba de recalcularse; `onChange` recibe la política elegida.
 * @returns El selector y lo que lo acompaña.
 */
export function PolicySelect({ toolName, policy, source, saved = false, error, recalculated, onChange }: Props) {
  const id = useId();
  const errorId = error === undefined ? undefined : `${id}-error`;
  const recalculatedId = recalculated === undefined ? undefined : `${id}-recalculated`;
  return (
    <>
      <span className={styles.row}>
        <Select
          label={t('policySelect.label', { tool: toolName })}
          value={policy}
          aria-invalid={error !== undefined}
          aria-describedby={[errorId, recalculatedId].filter(Boolean).join(' ') || undefined}
          onChange={(event) => onChange(Number(event.target.value) as Policy)}
        >
          <option value={Policy.Allow}>{policyText(Policy.Allow)}</option>
          <option value={Policy.Block}>{policyText(Policy.Block)}</option>
          <option value={Policy.RequireApproval}>{policyText(Policy.RequireApproval)}</option>
        </Select>
        <PolicyMark source={source} />
        <SavedHint text={saved ? t('policySelect.saved') : ''} />
      </span>
      {error !== undefined && (
        <span id={errorId} role="alert" className={errorStyles.error}>
          {error}
        </span>
      )}
      {recalculated !== undefined && (
        <span id={recalculatedId} className={styles.recalculated}>
          {t('policySelect.recalculated', { policy: policyText(recalculated) })}
        </span>
      )}
    </>
  );
}
