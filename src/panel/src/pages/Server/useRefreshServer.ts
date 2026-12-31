import { useMutation, useQueryClient } from '@tanstack/react-query';
import { api, type Tool } from '../../api/client';
import { policyMutationKey, withPolicies } from './useToolPolicies';

/**
 * Relectura de las herramientas de un servidor. Si va bien, la respuesta sustituye al servidor en caché y la lista
 * de Servidores se invalida. Si falla, se invalidan los dos: la gateway puede haber confirmado antes del error.
 * Las políticas guardadas mientras leía se conservan: la respuesta puede ser anterior a ellas. Si algún envío de
 * política terminó mientras leía, también con error (pudo guardarse), se vuelve a pedir el servidor.
 * @param id - Servidor que está en pantalla.
 * @param onRead - Se llama cuando una relectura de ese servidor va bien.
 * @returns El envío, lo que toca a ese servidor (si está leyendo, su resultado y su error) y cómo descartarlo.
 */
export function useRefreshServer(id: string, onRead: () => void) {
  const queryClient = useQueryClient();
  const settledPolicies = (serverId: string) =>
    queryClient
      .getMutationCache()
      .findAll({ mutationKey: policyMutationKey(serverId) })
      .filter((mutation) => mutation.state.status === 'success' || mutation.state.status === 'error');
  const { mutate, reset, variables, isPending, data, error } = useMutation({
    mutationFn: api.refreshServer,
    networkMode: 'always',
    onMutate: (serverId) => new Set(settledPolicies(serverId)),
    onSuccess: async (result, serverId, settledBefore) => {
      // Un GET que saliera antes no debe pisar lo que acaba de llegar.
      await queryClient.cancelQueries({ queryKey: ['server', serverId] });
      const settledMeanwhile = settledPolicies(serverId).filter((mutation) => !settledBefore.has(mutation));
      const saved = settledMeanwhile
        .filter((mutation) => mutation.state.status === 'success')
        .map((mutation) => mutation.state.data as Tool);
      queryClient.setQueryData(['server', serverId], withPolicies(result.server, saved));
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
