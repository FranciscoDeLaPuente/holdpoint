import { useCallback, useEffect, useRef, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useBlocker, useNavigate, type BlockerFunction } from 'react-router';
import { api, ApiError } from '../../api/client';
import { ServerForm, type ServerFormValues } from '../../components/ServerForm/ServerForm';
import { ErrorCode } from '../../domain/enums';
import { t } from '../../i18n';
import { errorText } from '../../i18n/errors';
import { usePageTitle } from '../../navigation/usePageTitle';
import { ConfirmDialog } from '../../ui/ConfirmDialog/ConfirmDialog';
import styles from './ServerNew.module.css';

/**
 * Pantalla Alta de servidor (/servers/new). Mientras conecta, salir pide confirmación e interrumpe el intento.
 * @returns La pantalla, con el envío conectado a `ServerForm`.
 */
export function ServerNew() {
  const name = t('screen.serverNew');
  usePageTitle(name);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [values, setValues] = useState<ServerFormValues>({ name: '', url: '', credential: '' });
  const nameRef = useRef<HTMLInputElement>(null);
  const credentialRef = useRef<HTMLInputElement>(null);
  // Se leen en el momento de navegar o de responder, antes de que React vuelva a pintar: por eso son refs.
  const connecting = useRef(false);
  const attempt = useRef<AbortController | null>(null);

  // La credencial no va como variable de la mutación, para que no quede en la caché; con `gcTime: 0` la mutación
  // (y con ella lo que envió) se descarta al dejar la pantalla.
  const register = useMutation({
    mutationFn: (controller: AbortController) => api.registerServer(values, controller.signal),
    networkMode: 'always',
    gcTime: 0,
    onSuccess: ({ id }, controller) => {
      // Si ya se había salido del alta, la respuesta no mueve de pantalla.
      if (controller.signal.aborted) return;
      connecting.current = false;
      // La lista en caché ya no vale: sin ella, Servidores carga la nueva en vez de mostrar la anterior.
      queryClient.removeQueries({ queryKey: ['servers'] });
      void navigate(`/servers/${id}`, { replace: true });
    },
    onError: () => {
      connecting.current = false;
      setValues((current) => ({ ...current, credential: '' }));
    },
  });

  // Ir a /login (salir o sesión caducada) no pregunta.
  const blocker = useBlocker(
    useCallback<BlockerFunction>(({ nextLocation }) => connecting.current && nextLocation.pathname !== '/login', []),
  );

  // Al dejar la pantalla por cualquier camino se corta el intento en curso.
  useEffect(() => () => attempt.current?.abort(), []);

  const failure = register.error instanceof ApiError ? register.error : undefined;
  const nameTaken = failure?.code === ErrorCode.ServerNameTaken;

  // Llega una respuesta de error con el diálogo abierto: ya no hay nada que interrumpir.
  useEffect(() => {
    if (register.isError && blocker.state === 'blocked') blocker.reset();
  }, [register.isError, blocker]);

  // Tras un fallo, el foco va al campo que hay que corregir (cuando el diálogo ya está cerrado).
  useEffect(() => {
    if (register.error) (nameTaken ? nameRef : credentialRef).current?.focus();
  }, [register.error, nameTaken]);

  function submit() {
    if (connecting.current) return;
    connecting.current = true;
    attempt.current = new AbortController();
    register.mutate(attempt.current);
  }

  function stay() {
    if (blocker.state === 'blocked') blocker.reset();
  }

  function interrupt() {
    if (blocker.state !== 'blocked') return;
    blocker.proceed();
    attempt.current?.abort();
  }

  return (
    <>
      <h1 className={styles.title}>{name}</h1>
      <ServerForm
        values={values}
        connecting={register.isPending}
        error={register.isError && !nameTaken ? errorText(failure?.code, failure?.reason) : undefined}
        nameError={nameTaken ? errorText(failure.code) : undefined}
        onChange={(field, value) => setValues((current) => ({ ...current, [field]: value }))}
        onSubmit={submit}
        onUrlRejected={register.reset}
        onCancel={() => void navigate('/servers')}
        nameRef={nameRef}
        credentialRef={credentialRef}
      />
      <ConfirmDialog
        open={blocker.state === 'blocked' && register.isPending}
        title={t('leaveDialog.title')}
        message={t('leaveDialog.message')}
        cancelLabel={t('leaveDialog.stay')}
        confirmLabel={t('leaveDialog.leave')}
        onCancel={stay}
        onConfirm={interrupt}
      />
    </>
  );
}
