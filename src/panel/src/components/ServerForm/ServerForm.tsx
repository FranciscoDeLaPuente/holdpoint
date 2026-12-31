import { useRef, useState, type FormEvent, type Ref } from 'react';
import { t } from '../../i18n';
import { Button } from '../../ui/Button/Button';
import { ErrorState } from '../../ui/ErrorState/ErrorState';
import { TextField } from '../../ui/TextField/TextField';
import styles from './ServerForm.module.css';

// Longitudes máximas de cada campo (historia 1.1).
const maxLengths = { name: 100, url: 2048, credential: 4096 };

// La URL empieza por http:// o https://; los espacios de delante los recorta la gateway, que valida el resto.
const httpUrl = /^\s*https?:\/\//i;

/** Valores del formulario de alta. */
export type ServerFormValues = { name: string; url: string; credential: string };

/** Propiedades del formulario de alta de servidor. */
export type ServerFormProps = {
  /** Valores de los tres campos. */
  values: ServerFormValues;
  /** Hay un intento de conexión en curso. */
  connecting: boolean;
  /** Texto del aviso general, ya traducido; sin él no hay aviso. */
  error?: string;
  /** Texto del error del nombre, ya traducido. */
  nameError?: string;
  /** La credencial se borró tras un fallo y no se ha vuelto a escribir ni a enviar: cambia su ayuda. */
  credentialErased?: boolean;
  /** Se llama al cambiar un campo. */
  onChange: (field: keyof ServerFormValues, value: string) => void;
  /** Se llama al enviar, solo con nombre y URL (con http:// o https://), los campos dentro de su longitud y sin nada en curso. */
  onSubmit: () => void;
  /** Se llama al rechazar la URL en el envío, para retirar el error de un intento anterior. */
  onUrlRejected?: () => void;
  /** Se llama con «Cancelar». */
  onCancel: () => void;
  /** Referencia al campo del nombre, para enfocarlo. */
  nameRef?: Ref<HTMLInputElement>;
  /** Referencia al campo de la credencial, para enfocarlo. */
  credentialRef?: Ref<HTMLInputElement>;
};

/**
 * Formulario de alta de servidor (maqueta key-servers.html). No pide datos ni navega.
 * Al enviar una URL sin http:// ni https:// avisa bajo el campo y no llama a `onSubmit`.
 * @param props - Valores, estado y manejadores.
 * @returns El formulario.
 */
export function ServerForm(props: ServerFormProps) {
  const { values } = props;
  const urlRef = useRef<HTMLInputElement>(null);
  // La URL se rechazó al enviar: el aviso dura hasta que se cambia.
  const [urlRejected, setUrlRejected] = useState(false);
  const tooLong = (field: keyof ServerFormValues) =>
    values[field].length > maxLengths[field] ? t('serverForm.maxLength', { n: maxLengths[field] }) : undefined;
  const fields = ['name', 'url', 'credential'] as const;
  // La credencial es opcional, pero no vale solo con espacios.
  const canSubmit =
    !props.connecting &&
    fields.every((field) => !tooLong(field)) &&
    values.name.trim() !== '' &&
    values.url.trim() !== '' &&
    (values.credential === '' || values.credential.trim() !== '');

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!canSubmit) return;
    if (!httpUrl.test(values.url)) {
      setUrlRejected(true);
      urlRef.current?.focus();
      props.onUrlRejected?.();
      return;
    }
    props.onSubmit();
  }

  return (
    <form onSubmit={submit} noValidate>
      {props.error !== undefined && <ErrorState message={props.error} />}
      <div className={styles.fields}>
        <div>
          <TextField
            label={t('serverForm.name')}
            ref={props.nameRef}
            value={values.name}
            onChange={(e) => props.onChange('name', e.target.value)}
            autoComplete="off"
            error={tooLong('name') ?? props.nameError}
          />
        </div>
        <div>
          <TextField
            label={t('serverForm.url')}
            ref={urlRef}
            value={values.url}
            onChange={(e) => {
              setUrlRejected(false);
              props.onChange('url', e.target.value);
            }}
            autoComplete="off"
            error={tooLong('url') ?? (urlRejected ? t('serverForm.invalidUrl') : undefined)}
          />
        </div>
        <div>
          <TextField
            label={t('serverForm.credential')}
            type="password"
            ref={props.credentialRef}
            value={values.credential}
            onChange={(e) => props.onChange('credential', e.target.value)}
            // Que el navegador no rellene aquí la contraseña con la que se entra al panel.
            autoComplete="new-password"
            hint={t(props.credentialErased ? 'serverForm.credentialErased' : 'serverForm.credentialHint')}
            error={tooLong('credential')}
          />
        </div>
        <div className={styles.actions}>
          <Button type="submit" disabled={!canSubmit}>
            {props.connecting ? t('serverForm.connecting') : t('serverForm.submit')}
          </Button>
          <Button variant="secondary" onClick={props.onCancel}>
            {t('serverForm.cancel')}
          </Button>
        </div>
      </div>
    </form>
  );
}
