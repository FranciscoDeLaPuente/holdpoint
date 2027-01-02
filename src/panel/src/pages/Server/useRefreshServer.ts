import { useMutation, useQueryClient } from '@tanstack/react-query';
import { api, type Server, type Tool } from '../../api/client';
import { ClassificationSource, type Policy } from '../../domain/enums';
import { isRecalculated } from './useRecalculated';
import { settingMutationKey, withSaved, type Saved, type Setting } from './useToolSettings';

const policiesById = (tools: Tool[]) => Object.fromEntries(tools.map((tool) => [tool.id, tool.policy]));

/**
 * Relectura de las herramientas de un servidor. Si va bien, la respuesta sustituye al servidor en caché y la lista
 * de Servidores se invalida. Si falla, se invalidan los dos: la gateway puede haber confirmado antes del error.
 * Los ajustes guardados mientras leía se conservan: la respuesta puede ser anterior a ellos. Si algún envío de
 * ajustes terminó mientras leía, también con error (pudo guardarse), se vuelve a pedir el servidor.
 * @param id - Servidor que está en pantalla.
 * @param onRead - Se llama cuando una relectura va bien, con el servidor que se leyó (puede que ya no esté en
 * pantalla), la política propuesta nueva de las herramientas en las que la relectura la cambió, por id, y los ids de
 * las herramientas con un envío terminado mientras leía.
 * @param onFailedRead - Se llama cuando una relectura da error y el servidor que se vuelve a pedir trae políticas
 * propuestas nuevas por un cambio de clasificación derivada: sí se había aplicado.
 * @returns El envío, lo que toca a ese servidor (si está leyendo, su resultado y su error) y cómo descartarlo.
 */
export function useRefreshServer(
  id: string,
  onRead: (serverId: string, recalculated: Record<string, Policy>, changedMeanwhile: string[]) => void,
  onFailedRead: (recalculated: Record<string, Policy>) => void,
) {
  const queryClient = useQueryClient();
  const settledSettings = (serverId: string) =>
    queryClient
      .getMutationCache()
      .findAll({ mutationKey: settingMutationKey(serverId) })
      .filter((mutation) => mutation.state.status === 'success' || mutation.state.status === 'error');
  const { mutate, reset, variables, isPending, data, error } = useMutation({
    mutationFn: api.refreshServer,
    networkMode: 'always',
    onMutate: (serverId) => ({
      settled: new Set(settledSettings(serverId)),
      server: queryClient.getQueryData<Server>(['server', serverId]),
    }),
    onSuccess: async (result, serverId, atStart) => {
      // Un GET que saliera antes no debe pisar lo que acaba de llegar.
      await queryClient.cancelQueries({ queryKey: ['server', serverId] });
      const settledMeanwhile = settledSettings(serverId).filter((mutation) => !atStart.settled.has(mutation));
      // `withSaved` las aplica en orden: `findAll` las da por orden de creación, que en cada herramienta es el de
      // guardado porque comparten cola.
      const saved = settledMeanwhile
        .filter((mutation) => mutation.state.status === 'success')
        .map((mutation) => {
          const { setting } = mutation.state.variables as { setting: Setting };
          return { setting, tool: mutation.state.data } as Saved;
        });
      // Las políticas de antes: las que había al pulsar, por si un `GET` se adelantó, y las de ahora.
      const befores = [atStart.server, queryClient.getQueryData<Server>(['server', serverId])].flatMap(
        (server) => server?.tools ?? [],
      );
      const next = withSaved(result.server, saved);
      queryClient.setQueryData(['server', serverId], next);
      if (settledMeanwhile.length > 0) void queryClient.invalidateQueries({ queryKey: ['server', serverId] });
      const recalculated = next.tools.filter(
        (tool) =>
          result.changed.includes(tool.name) &&
          befores.some((before) => before.id === tool.id && isRecalculated(tool, before.policy)),
      );
      // Con error también cuentan: el ajuste pudo guardarse.
      const changedMeanwhile = settledMeanwhile.map(
        (mutation) => (mutation.state.variables as { toolId: string }).toolId,
      );
      onRead(serverId, policiesById(recalculated), changedMeanwhile);
      void queryClient.invalidateQueries({ queryKey: ['servers'] });
    },
    onError: (_, serverId, atStart) => {
      // Sin `await`: el error y el botón no esperan a que llegue el servidor.
      void queryClient.invalidateQueries({ queryKey: ['server', serverId] }).then(() => {
        const now = queryClient.getQueryData<Server>(['server', serverId]);
        const recalculated = (now?.tools ?? []).filter(
          (tool) =>
            tool.classificationSource !== ClassificationSource.Manual &&
            atStart?.server?.tools.some(
              (before) =>
                before.id === tool.id &&
                before.classification !== tool.classification &&
                isRecalculated(tool, before.policy),
            ),
        );
        onFailedRead(policiesById(recalculated));
      });
      void queryClient.invalidateQueries({ queryKey: ['servers'] });
    },
  });
  // El id va como variable: si cambia la ruta, lo de otro servidor no se muestra aquí.
  const current = variables === id;
  return {
    refresh: () => mutate(id),
    refreshing: current && isPending,
    result: current ? data : undefined,
    refreshError: current ? error : null,
    dismiss: reset,
  };
}
