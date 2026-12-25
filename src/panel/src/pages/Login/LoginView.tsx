import type { FormEvent, Ref } from 'react';
import { t } from '../../i18n';
import { Button } from '../../ui/Button/Button';
import { TextField } from '../../ui/TextField/TextField';
import styles from './Login.module.css';

/** Propiedades de la presentación de Entrar. */
export type LoginViewProps = {
  /** Valor del campo de usuario. */
  username: string;
  /** Valor del campo de contraseña. */
  password: string;
  /** Hay un envío en curso: el botón queda desactivado. */
  submitting: boolean;
  /** Texto del error ya traducido; sin él no hay error. */
  error: string | null;
  /** Solo con credenciales incorrectas se marcan los campos como inválidos. */
  credentialsInvalid?: boolean;
  /** Se llama al cambiar el usuario. */
  onUsernameChange: (value: string) => void;
  /** Se llama al cambiar la contraseña. */
  onPasswordChange: (value: string) => void;
  /** Se llama al enviar el formulario. */
  onSubmit: (event: FormEvent<HTMLFormElement>) => void;
  /** Referencia al campo de usuario, para enfocarlo. */
  usernameRef?: Ref<HTMLInputElement>;
  /** Referencia al campo de contraseña, para enfocarlo. */
  passwordRef?: Ref<HTMLInputElement>;
};

/**
 * Presentación de la pantalla Entrar (maqueta key-login.html); la lógica vive en Login.
 * @param props - Valores, estado y manejadores del formulario.
 * @returns El formulario de acceso.
 */
export function LoginView(props: LoginViewProps) {
  const invalid = props.credentialsInvalid === true;
  return (
    <div className={styles.page}>
      <form className={styles.card} onSubmit={props.onSubmit} noValidate>
        <h1 className={styles.title}>{t('app.name')}</h1>
        {props.error !== null && (
          <div className={styles.error} role="alert">
            {props.error}
          </div>
        )}
        <div className={styles.fields}>
          <TextField
            label={t('login.username')}
            ref={props.usernameRef}
            value={props.username}
            onChange={(e) => props.onUsernameChange(e.target.value)}
            autoComplete="username"
            invalid={invalid}
          />
          <TextField
            label={t('login.password')}
            type="password"
            ref={props.passwordRef}
            value={props.password}
            onChange={(e) => props.onPasswordChange(e.target.value)}
            autoComplete="current-password"
            invalid={invalid}
          />
        </div>
        <Button type="submit" disabled={props.submitting} className={styles.submit}>
          {t('login.submit')}
        </Button>
      </form>
    </div>
  );
}
