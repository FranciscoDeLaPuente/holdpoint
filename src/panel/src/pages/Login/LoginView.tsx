import type { FormEvent, Ref } from 'react';
import { t } from '../../i18n';
import { Button } from '../../ui/Button/Button';
import { TextField } from '../../ui/TextField/TextField';
import styles from './Login.module.css';

export type LoginViewProps = {
  username: string;
  password: string;
  submitting: boolean;
  // Texto del error ya traducido; sin él no hay error.
  error: string | null;
  // Solo con credenciales incorrectas se marcan los campos como inválidos.
  credentialsInvalid?: boolean;
  onUsernameChange: (value: string) => void;
  onPasswordChange: (value: string) => void;
  onSubmit: (event: FormEvent<HTMLFormElement>) => void;
  usernameRef?: Ref<HTMLInputElement>;
  passwordRef?: Ref<HTMLInputElement>;
};

// Presentación de la pantalla Entrar (maqueta key-login.html); la lógica vive en Login.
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
