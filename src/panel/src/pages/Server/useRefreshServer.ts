import { useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '../../api/client';
import { settingMutationKey, withSaved, type Saved, type Setting } from './useToolSettings';

/**
 * Relectura de las herramientas de un servidor. Si va bien, la respuesta sustituye al servidor en caché y la lista
 * de Servidores se invalida. Si falla, se invalidan los dos: la gateway puede haber confirmado antes del error.
 * Los ajustes guardados mientras leía se conservan: la respuesta puede ser anterior a ellos. Si algún envío de
 * ajustes terminó mientras leía, también con error (pudo guardarse), se vuelve a pedir el servidor.
 * @param id - Servidor que está en pantalla.
 * @param onRead - Se llama cuando una relectura de ese servidor va bien.
 * @returns El envío, lo que toca a ese servidor (si está leyendo, su resultado y su error) y cómo descartarlo.
 */
export function useRefreshServer(id: string, onRead: () => void) {
  const queryClient = useQueryClient();
  const settledSettings = (serverId: string) =>
    queryClient
      .getMutationCache()
      .findAll({ mutationKey: settingMutationKey(serverId) })
      .filter((mutation) => mutation.state.status === 'success' || mutation.state.status === 'error');
  const { mutate, reset, variables, isPending, data, error } = useMutation({
    mutationFn: api.refreshServer,
    networkMode: 'always',
    onMutate: (serverId) => new Set(settledSettings(serverId)),
    onSuccess: async (result, serverId, settledBefore) => {
      // Un GET que saliera antes no debe pisar lo que acaba de llegar.
      await queryClient.cancelQueries({ queryKey: ['server', serverId] });
      const settledMeanwhile = settledSettings(serverId).filter((mutation) => !settledBefore.has(mutation));
      // `withSaved` las aplica en orden: `findAll` las da por orden de creación, que en cada herramienta es el de
      // guardado porque comparten cola.
      const saved = settledMeanwhile
        .filter((mutation) => mutation.state.status === 'success')
        .map((mutation) => {
          const { setting } = mutation.state.variables as { setting: Setting };
          return { setting, tool: mutation.state.data } as Saved;
        });
      queryClient.setQueryData(['server', serverId], withSaved(result.server, saved));
      if (settledMeanwhile.length > 0) void queryClient.invalidateQueries({ queryKey: ['server', serverId] });
      onRead();
      void queryClient.invalidateQueries({ queryKey: ['servers'] });
    },
    onError: (_, serverId) => {
      void queryClient.invalidateQueries({ queryKey: ['server', serverId] });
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
