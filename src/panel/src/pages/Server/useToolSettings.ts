import { notifyManager, useMutation, useQueryClient, type QueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { api, ApiError, type Server, type Tool } from '../../api/client';
import type { SelectorState } from '../../components/ToolTable/ToolTable';
import { ErrorCode, type Classification, type Policy } from '../../domain/enums';
import { errorText } from '../../i18n/errors';

/** Ajuste de una herramienta que cambia el administrador. */
export type Setting = 'classification' | 'policy';

/** Estado de un selector. `retired`: el fallo es que la herramienta ya no existe, y se olvida al volver a leer. */
type State<T> = SelectorState<T> & { retired?: boolean };

/** Lo que los selectores de una herramienta muestran además de lo que hay en caché. */
export type ToolState = { classification?: State<Classification>; policy?: State<Policy> };

type Change = { serverId: string; toolId: string } & (
  | { setting: 'classification'; value: Classification }
  | { setting: 'policy'; value: Policy }
);

/** Lo que devolvió el guardado de un ajuste. */
export type Saved = { setting: Setting; tool: Tool };

const SAVED_MILLISECONDS = 3000;

/**
 * Clave de los envíos de ajustes de un servidor.
 * @param serverId - Servidor.
 * @returns La clave de sus mutaciones.
 */
export const settingMutationKey = (serverId: string) => ['toolSetting', serverId];

// Qué se copia de cada respuesta. La de política no copia la clasificación: puede ser más antigua que una relectura.
// La de clasificación trae la corregida, que no depende de la derivada, y la política que sale de ella.
const copied: Record<Setting, (tool: Tool) => Partial<Tool>> = {
  classification: ({ classification, classificationSource, policy, policySource }) => ({
    classification,
    classificationSource,
    policy,
    policySource,
  }),
  policy: ({ policy, policySource }) => ({ policy, policySource }),
};

/**
 * El servidor con lo que se ha guardado de sus herramientas. Nunca copia el nombre ni la descripción, ni recupera una
 * herramienta que ya no está.
 * @param server - Servidor tal como está.
 * @param saved - Respuestas de los guardados, en el orden en que se guardaron.
 * @returns El servidor con esos ajustes.
 */
export function withSaved(server: Server, saved: Saved[]): Server {
  return {
    ...server,
    tools: server.tools.map((tool) =>
      saved.reduce(
        (current, { setting, tool: response }) =>
          response.id === current.id ? { ...current, ...copied[setting](response) } : current,
        tool,
      ),
    ),
  };
}

const send = (change: Change) =>
  change.setting === 'policy'
    ? api.setToolPolicy(change.toolId, change.value)
    : api.setToolClassification(change.toolId, change.value);

const selectorKey = ({ toolId, setting }: Change) => `${toolId}/${setting}`;

// `sent`: el último envío de cada herramienta, de cualquiera de sus ajustes. `last`: el último cambio de cada
// selector. Va por cliente y no por pantalla: al salir y volver, el cambio nuevo sigue esperando al anterior.
type Queue = { sent: Map<string, Promise<Tool>>; last: Map<string, Change> };
const queues = new WeakMap<QueryClient, Queue>();

function queueOf(queryClient: QueryClient) {
  const queue: Queue = queues.get(queryClient) ?? { sent: new Map(), last: new Map() };
  queues.set(queryClient, queue);
  return queue;
}

/**
 * Guardado de la clasificación y la política de las herramientas de un servidor. Los envíos de una herramienta salen
 * de uno en uno y en orden; los de herramientas distintas, en paralelo. Solo el último de cada selector cambia lo que
 * ese selector muestra.
 * @param serverId - Servidor que está en pantalla.
 * @returns El estado de los selectores por id de herramienta, el envío de cada ajuste y cómo olvidar los errores de
 * herramientas retiradas.
 */
export function useToolSettings(serverId: string) {
  const queryClient = useQueryClient();
  const [states, setStates] = useState<Record<string, ToolState>>({});
  const timers = useRef(new Map<string, ReturnType<typeof setTimeout>>());
  useEffect(() => {
    const pending = timers.current;
    return () => pending.forEach(clearTimeout);
  }, []);
  const show = ({ toolId, setting }: Change, state: State<Change['value']>) =>
    setStates((all) => ({ ...all, [toolId]: { ...all[toolId], [setting]: state } }));
  const isLast = (change: Change) => queueOf(queryClient).last.get(selectorKey(change)) === change;

  const { mutate } = useMutation({
    mutationKey: settingMutationKey(serverId),
    // Sin red, la petición falla y se ve el error, en vez de quedarse esperando.
    networkMode: 'always',
    // No se usa `scope`: sus mutaciones en espera no salen mientras la pestaña está oculta.
    mutationFn: (change: Change) => {
      const queue = queueOf(queryClient);
      const previous = queue.sent.get(change.toolId) ?? Promise.resolve();
      const sent = previous.catch(() => undefined).then(() => send(change));
      queue.sent.set(change.toolId, sent);
      queue.last.set(selectorKey(change), change);
      return sent;
    },
    onSuccess: async (tool, change) => {
      const queryKey = ['server', change.serverId];
      // Un GET que saliera antes traería lo anterior: se descarta y se vuelve a pedir.
      const fetching = queryClient.isFetching({ queryKey }) > 0;
      if (fetching) await queryClient.cancelQueries({ queryKey });
      queryClient.setQueryData<Server>(
        queryKey,
        (server) => server && withSaved(server, [{ setting: change.setting, tool }]),
      );
      if (fetching) void queryClient.invalidateQueries({ queryKey });
      // Detrás del aviso de la caché: si no, el selector enseñaría un momento el valor anterior.
      notifyManager.schedule(() => {
        // Se mira aquí: entre la respuesta y este aviso puede haber otro cambio.
        if (!isLast(change)) return;
        show(change, { saved: true });
        timers.current.set(selectorKey(change), setTimeout(() => show(change, {}), SAVED_MILLISECONDS));
      });
    },
    onError: (failure, change) => {
      const code = failure instanceof ApiError ? failure.code : undefined;
      // Con otro fallo puede haberse guardado igualmente: lo dice el servidor.
      if (code !== ErrorCode.ToolNotFound && code !== ErrorCode.Forbidden) {
        void queryClient.invalidateQueries({ queryKey: ['server', change.serverId] });
      }
      if (isLast(change)) show(change, { error: errorText(code), retired: code === ErrorCode.ToolNotFound });
    },
  });

  function save(change: Change) {
    clearTimeout(timers.current.get(selectorKey(change)));
    show(change, { choice: change.value });
    mutate(change);
  }

  return {
    states,
    changeClassification: (toolId: string, value: Classification) =>
      save({ serverId, toolId, setting: 'classification', value }),
    changePolicy: (toolId: string, value: Policy) => save({ serverId, toolId, setting: 'policy', value }),
    forgetRetired: () =>
      setStates((all) =>
        Object.fromEntries(
          Object.entries(all).map(([toolId, state]) => [
            toolId,
            {
              classification: state.classification?.retired ? undefined : state.classification,
              policy: state.policy?.retired ? undefined : state.policy,
            },
          ]),
        ),
      ),
  };
}
