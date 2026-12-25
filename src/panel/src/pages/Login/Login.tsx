import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useLocation, useNavigate } from 'react-router';
import { api, ApiError } from '../../api/client';
import { ErrorCode } from '../../domain/enums';
import { t } from '../../i18n';
import { errorText } from '../../i18n/errors';
import { LoginView } from './LoginView';

/**
 * Pantalla Entrar (/login). Tras entrar vuelve a la ruta pedida (estado de la navegación) o va a «/».
 * @returns La pantalla, con su lógica de envío conectada a `LoginView`.
 */
export function Login() {
  const navigate = useNavigate();
  const location = useLocation();
  const queryClient = useQueryClient();
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const usernameRef = useRef<HTMLInputElement>(null);
  const passwordRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    document.title = t('login.pageTitle');
  }, []);

  const login = useMutation({
    mutationFn: () => api.login(username, password),
    onSuccess: (me) => {
      queryClient.setQueryData(['me'], me);
      const from = (location.state as { from?: string } | null)?.from;
      navigate(from ?? '/', { replace: true });
    },
    onError: (error) => {
      // Solo con credenciales incorrectas se vacía la contraseña; ante otro fallo se conserva todo.
      if (error instanceof ApiError && error.code === ErrorCode.InvalidCredentials) {
        setPassword('');
        passwordRef.current?.focus();
      }
    },
  });

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (login.isPending) return;
    if (username === '') return usernameRef.current?.focus();
    if (password === '') return passwordRef.current?.focus();
    login.mutate();
  }

  const error = login.isError ? errorText(login.error instanceof ApiError ? login.error.code : undefined) : null;

  return (
    <LoginView
      username={username}
      password={password}
      submitting={login.isPending}
      error={error}
      credentialsInvalid={login.error instanceof ApiError && login.error.code === ErrorCode.InvalidCredentials}
      onUsernameChange={setUsername}
      onPasswordChange={setPassword}
      onSubmit={submit}
      usernameRef={usernameRef}
      passwordRef={passwordRef}
    />
  );
}
