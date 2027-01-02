import { notifyManager, useMutation, useQueryClient, type QueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { api, ApiError, type Server, type Tool } from '../../api/client';
import type { SelectorState } from '../../components/ToolTable/ToolTable';
import { ClassificationSource, ErrorCode, PolicySource, type Classification, type Policy } from '../../domain/enums';
import { errorText } from '../../i18n/errors';
import { isRecalculated, useRecalculated } from './useRecalculated';

/** Ajuste de una herramienta que cambia el administrador. */
export type Setting = 'classification' | 'policy';

/** Lo que había al fallar un envío. */
type Failure = {
  value: Classification | Policy;
  /** Política activa en ese momento: el error de la política solo vale mientras siga siendo esta. */
  policy: Policy;
  /** Política que había al hacer el cambio, para saber si se ha recalculado. */
  policyWhenChosen?: Policy;
  /** `dataUpdateCount` del servidor en caché: sube con cada lectura y con cada `setQueryData`. */
  reads: number;
  /** El fallo no dice si se guardó: lo dirá el servidor. */
  mayBeSaved: boolean;
};

/** Estado de un selector. `retired`: el fallo es que la herramienta ya no existe, y se olvida al volver a leer. */
type State<T> = SelectorState<T> & { retired?: boolean; failure?: Failure };

/** Lo que los selectores de una herramienta muestran además de lo que hay en caché. */
export type ToolState = { classification?: State<Classification>; policy?: State<Policy> };

// `policyWhenChosen`: la política que tenía la herramienta cuando el usuario hizo el cambio. Un `GET` puede traer la
// nueva antes que la respuesta, y entonces la caché ya no dice que se ha recalculado.
type Change = { serverId: string; toolId: string; policyWhenChosen?: Policy } & (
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

const selectorKey = (toolId: string, setting: Setting) => `${toolId}/${setting}`;

// Si el servidor trae como manual lo que se eligió, el envío que falló sí se hizo.
const isStored = (tool: Tool, setting: Setting, value: Classification | Policy) =>
  setting === 'policy'
    ? tool.policySource === PolicySource.Manual && tool.policy === value
    : tool.classificationSource === ClassificationSource.Manual && tool.classification === value;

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
 * ese selector muestra. Un envío que da error y sí se guardó se da por bueno cuando lo trae el servidor.
 * @param serverId - Servidor que está en pantalla.
 * @param tools - Sus herramientas tal como están en caché.
 * @param readAt - Cuándo se recibieron (`dataUpdatedAt`).
 * @returns El estado de los selectores y la política recalculada de cada herramienta, lo que hay que anunciar, el
 * envío de cada ajuste y lo que toca hacer tras una relectura, haya ido bien o no, y al cerrar su diálogo.
 */
export function useToolSettings(serverId: string, tools: Tool[] | undefined, readAt: number) {
  const queryClient = useQueryClient();
  const [states, setStates] = useState<Record<string, ToolState>>({});
  const recalculated = useRecalculated(serverId, tools, (toolId) => states[toolId]?.policy?.choice !== undefined);
  const timers = useRef(new Map<string, ReturnType<typeof setTimeout>>());
  useEffect(() => {
    const pending = timers.current;
    return () => pending.forEach(clearTimeout);
  }, []);
  const show = (toolId: string, setting: Setting, state: State<Classification | Policy>) =>
    setStates((all) => ({ ...all, [toolId]: { ...all[toolId], [setting]: state } }));
  const showSaved = (toolId: string, setting: Setting) => {
    const key = selectorKey(toolId, setting);
    clearTimeout(timers.current.get(key));
    show(toolId, setting, { saved: true });
    timers.current.set(key, setTimeout(() => show(toolId, setting, {}), SAVED_MILLISECONDS));
  };
  const isLast = (change: Change) =>
    queueOf(queryClient).last.get(selectorKey(change.toolId, change.setting)) === change;
  const cached = (id: string, toolId: string) =>
    queryClient.getQueryData<Server>(['server', id])?.tools.find((tool) => tool.id === toolId);
  const reads = (id: string) => queryClient.getQueryState(['server', id])?.dataUpdateCount ?? 0;
  // Se compara con las dos: con la del momento del cambio, por si un `GET` se adelantó; y con la de justo antes de la
  // respuesta, porque un segundo cambio puede devolver la política a la que había al principio.
  const notice = (tool: Tool, ...befores: (Policy | undefined)[]) => {
    if (befores.some((before) => before !== undefined && isRecalculated(tool, before))) {
      recalculated.add(tool.id, tool.policy);
    }
  };

  // Con cada lectura del servidor: se confirman los envíos que sí se hicieron y se quitan los errores de una política
  // que ya no es la activa.
  useEffect(() => {
    for (const tool of tools ?? []) {
      for (const setting of ['classification', 'policy'] as const) {
        const failure = states[tool.id]?.[setting]?.failure;
        if (!failure) continue;
        if (failure.mayBeSaved && reads(serverId) > failure.reads && isStored(tool, setting, failure.value)) {
          showSaved(tool.id, setting);
          if (setting === 'classification') notice(tool, failure.policy, failure.policyWhenChosen);
        } else if (setting === 'policy' && tool.policy !== failure.policy) {
          show(tool.id, setting, {});
        }
      }
    }
  }, [tools, readAt, states]);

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
      queue.last.set(selectorKey(change.toolId, change.setting), change);
      return sent;
    },
    onSuccess: async (tool, change) => {
      const queryKey = ['server', change.serverId];
      // Un GET que saliera antes traería lo anterior: se descarta y se vuelve a pedir.
      const fetching = queryClient.isFetching({ queryKey }) > 0;
      if (fetching) await queryClient.cancelQueries({ queryKey });
      const before = cached(change.serverId, change.toolId);
      queryClient.setQueryData<Server>(
        queryKey,
        (server) => server && withSaved(server, [{ setting: change.setting, tool }]),
      );
      if (change.setting === 'classification') notice(tool, before?.policy, change.policyWhenChosen);
      if (fetching) void queryClient.invalidateQueries({ queryKey });
      // Detrás del aviso de la caché: si no, el selector enseñaría un momento el valor anterior.
      notifyManager.schedule(() => {
        // Se mira aquí: entre la respuesta y este aviso puede haber otro cambio.
        if (isLast(change)) showSaved(change.toolId, change.setting);
      });
    },
    onError: (failure, change) => {
      const code = failure instanceof ApiError ? failure.code : undefined;
      const rejected = code === ErrorCode.ToolNotFound || code === ErrorCode.Forbidden;
      const tool = cached(change.serverId, change.toolId);
      if (isLast(change)) {
        show(change.toolId, change.setting, {
          error: errorText(code),
          retired: code === ErrorCode.ToolNotFound,
          failure: tool && {
            value: change.value,
            policy: tool.policy,
            policyWhenChosen: change.policyWhenChosen,
            reads: reads(change.serverId),
            mayBeSaved: !rejected && code !== ErrorCode.InvalidRequest,
          },
        });
      }
      // Con otro fallo puede haberse guardado igualmente: lo dice el servidor.
      if (!rejected) void queryClient.invalidateQueries({ queryKey: ['server', change.serverId] });
    },
  });

  function save(change: Change) {
    clearTimeout(timers.current.get(selectorKey(change.toolId, change.setting)));
    show(change.toolId, change.setting, { choice: change.value });
    recalculated.forget(change.toolId);
    mutate({ ...change, policyWhenChosen: cached(change.serverId, change.toolId)?.policy });
  }

  return {
    states: Object.fromEntries(
      (tools ?? []).map((tool) => [tool.id, { ...states[tool.id], recalculated: recalculated.visible[tool.id] }]),
    ),
    announcement: recalculated.announcement,
    changeClassification: (toolId: string, value: Classification) =>
      save({ serverId, toolId, setting: 'classification', value }),
    changePolicy: (toolId: string, value: Policy) => save({ serverId, toolId, setting: 'policy', value }),
    /**
     * Tras una relectura: olvida los errores de herramientas retiradas y, si es del servidor en pantalla, avisa de lo
     * que haya recalculado. Los avisos de `changedMeanwhile`, cambiadas por el usuario mientras leía, se conservan.
     */
    reread: (readServerId: string, policies: Record<string, Policy>, changedMeanwhile: string[]) => {
      if (readServerId === serverId) recalculated.replace(policies, changedMeanwhile);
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
      );
    },
    dialogClosed: recalculated.release,
    /** Suma avisos sin quitar los que hay, para una relectura que dio error y sí se aplicó (no tiene diálogo). */
    addRecalculated: (policies: Record<string, Policy>) =>
      Object.entries(policies).forEach(([toolId, policy]) => recalculated.add(toolId, policy)),
  };
}
