import { useId } from 'react';
import { Classification, ClassificationSource } from '../../domain/enums';
import { t } from '../../i18n';
import { SavedHint } from '../../ui/SavedHint/SavedHint';
import { Select } from '../../ui/Select/Select';
import errorStyles from '../../ui/settingError.module.css';
import styles from './ClassificationSelect.module.css';

type Props = {
  toolName: string;
  classification: Classification;
  source: ClassificationSource;
  saved?: boolean;
  error?: string;
  onChange: (classification: Classification) => void;
};

/**
 * Selector de la clasificación de una herramienta, con la marca «Manual», el aviso de guardado y el error. Nunca se
 * desactiva: así no pierde el foco.
 * @param props - `toolName` da nombre al selector; `classification` es la opción elegida y `source` el origen de la
 * clasificación; `saved` muestra «Guardado»; `error` es el texto del último fallo; `onChange` recibe la
 * clasificación elegida.
 * @returns El selector y lo que lo acompaña.
 */
export function ClassificationSelect({ toolName, classification, source, saved = false, error, onChange }: Props) {
  const id = useId();
  const errorId = error === undefined ? undefined : `${id}-error`;
  return (
    <>
      <Select
        label={t('classificationSelect.label', { tool: toolName })}
        value={classification}
        aria-invalid={error !== undefined}
        aria-describedby={errorId}
        onChange={(event) => onChange(Number(event.target.value) as Classification)}
      >
        <option value={Classification.ReadOnly}>{t('classification.1')}</option>
        <option value={Classification.Normal}>{t('classification.2')}</option>
        <option value={Classification.Destructive}>{t('classification.3')}</option>
        <option value={Classification.Unannotated}>{t('classification.4')}</option>
      </Select>
      <span className={styles.below}>
        <span className={styles.mark}>
          {source === ClassificationSource.Manual ? t('classificationSource.2') : ''}
        </span>
        <SavedHint text={saved ? t('classificationSelect.saved') : ''} />
      </span>
      {error !== undefined && (
        <span id={errorId} role="alert" className={errorStyles.error}>
          {error}
        </span>
      )}
    </>
  );
}
