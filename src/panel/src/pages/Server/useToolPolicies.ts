import { notifyManager, useMutation, useQueryClient, type QueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { api, ApiError, type Server, type Tool } from '../../api/client';
import { ErrorCode, type Policy } from '../../domain/enums';
import { errorText } from '../../i18n/errors';

/** Lo que un selector muestra además de la herramienta que hay en caché. */
export type PolicyState = {
  /** Lo último elegido, mientras no responde su envío. */
  choice?: Policy;
  /** Se acaba de guardar. */
  saved?: boolean;
  /** Texto del fallo del último envío. */
  error?: string;
  /** El fallo es que la herramienta ya no existe: se olvida al volver a leer. */
  retired?: boolean;
};

type Change = { serverId: string; toolId: string; policy: Policy };

const SAVED_MILLISECONDS = 3000;

/**
 * Clave de los envíos de políticas de un servidor.
 * @param serverId - Servidor.
 * @returns La clave de sus mutaciones.
 */
export const policyMutationKey = (serverId: string) => ['toolPolicy', serverId];

/**
 * El servidor con la política de las herramientas guardadas. Solo se copia la política: el resto de una respuesta
 * guardada puede ser más antiguo que una relectura. No recupera una herramienta que ya no está.
 * @param server - Servidor tal como está.
 * @param saved - Herramientas que devolvieron los guardados, en el orden en que se guardaron.
 * @returns El servidor con esas políticas.
 */
export function withPolicies(server: Server, saved: Tool[]): Server {
  const byId = new Map(saved.map((tool) => [tool.id, tool]));
  return {
    ...server,
    tools: server.tools.map((tool) => {
      const last = byId.get(tool.id);
      return last ? { ...tool, policy: last.policy, policySource: last.policySource } : tool;
    }),
  };
}

// El último envío de cada herramienta. Va por cliente y no por pantalla: al salir y volver, el cambio nuevo sigue
// esperando al anterior.
const queues = new WeakMap<QueryClient, Map<string, { change: Change; sent: Promise<Tool> }>>();

function queueOf(queryClient: QueryClient) {
  const queue = queues.get(queryClient) ?? new Map<string, { change: Change; sent: Promise<Tool> }>();
  queues.set(queryClient, queue);
  return queue;
}

/**
 * Guardado de la política de las herramientas de un servidor. Los envíos de una herramienta salen de uno en uno y en
 * orden; los de herramientas distintas, en paralelo. Solo el último de cada herramienta cambia lo que se ve.
 * @param serverId - Servidor que está en pantalla.
 * @returns El estado de cada selector por id de herramienta, el envío de un cambio y cómo olvidar los errores de
 * herramientas retiradas.
 */
export function useToolPolicies(serverId: string) {
  const queryClient = useQueryClient();
  const [states, setStates] = useState<Record<string, PolicyState>>({});
  const timers = useRef(new Map<string, ReturnType<typeof setTimeout>>());
  useEffect(() => {
    const pending = timers.current;
    return () => pending.forEach(clearTimeout);
  }, []);
  const show = (toolId: string, state: PolicyState) => setStates((all) => ({ ...all, [toolId]: state }));
  const isLast = (change: Change) => queueOf(queryClient).get(change.toolId)?.change === change;

  const { mutate } = useMutation({
    mutationKey: policyMutationKey(serverId),
    // Sin red, la petición falla y se ve el error, en vez de quedarse esperando.
    networkMode: 'always',
    // No se usa `scope`: sus mutaciones en espera no salen mientras la pestaña está oculta.
    mutationFn: (change: Change) => {
      const queue = queueOf(queryClient);
      const previous = queue.get(change.toolId)?.sent ?? Promise.resolve();
      const sent = previous.catch(() => undefined).then(() => api.setToolPolicy(change.toolId, change.policy));
      queue.set(change.toolId, { change, sent });
      return sent;
    },
    onSuccess: async (saved, change) => {
      const queryKey = ['server', change.serverId];
      // Un GET que saliera antes traería la política anterior: se descarta y se vuelve a pedir.
      const fetching = queryClient.isFetching({ queryKey }) > 0;
      if (fetching) await queryClient.cancelQueries({ queryKey });
      queryClient.setQueryData<Server>(queryKey, (server) => server && withPolicies(server, [saved]));
      if (fetching) void queryClient.invalidateQueries({ queryKey });
      // Detrás del aviso de la caché: si no, el selector enseñaría un momento el valor anterior.
      notifyManager.schedule(() => {
        // Se mira aquí: entre la respuesta y este aviso puede haber otro cambio.
        if (!isLast(change)) return;
        show(change.toolId, { saved: true });
        timers.current.set(change.toolId, setTimeout(() => show(change.toolId, {}), SAVED_MILLISECONDS));
      });
    },
    onError: (failure, change) => {
      const code = failure instanceof ApiError ? failure.code : undefined;
      // Con otro fallo puede haberse guardado igualmente: lo dice el servidor.
      if (code !== ErrorCode.ToolNotFound && code !== ErrorCode.Forbidden) {
        void queryClient.invalidateQueries({ queryKey: ['server', change.serverId] });
      }
      if (isLast(change)) show(change.toolId, { error: errorText(code), retired: code === ErrorCode.ToolNotFound });
    },
  });

  return {
    states,
    change: (toolId: string, policy: Policy) => {
      clearTimeout(timers.current.get(toolId));
      show(toolId, { choice: policy });
      mutate({ serverId, toolId, policy });
    },
    forgetRetired: () =>
      setStates((all) => Object.fromEntries(Object.entries(all).filter(([, state]) => !state.retired))),
  };
}
