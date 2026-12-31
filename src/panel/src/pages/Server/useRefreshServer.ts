import { useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '../../api/client';

/**
 * Relectura de las herramientas de un servidor. Si va bien, la respuesta sustituye al servidor en caché y la lista
 * de Servidores se invalida. Si falla, se invalidan los dos: la gateway puede haber confirmado antes del error.
 * @param id - Servidor que está en pantalla.
 * @returns El envío, lo que toca a ese servidor (si está leyendo, su resultado y su error) y cómo descartarlo.
 */
export function useRefreshServer(id: string) {
  const queryClient = useQueryClient();
  const { mutate, reset, variables, isPending, data, error } = useMutation({
    mutationFn: api.refreshServer,
    networkMode: 'always',
    onSuccess: async (result, serverId) => {
      // Un GET que saliera antes no debe pisar lo que acaba de llegar.
      await queryClient.cancelQueries({ queryKey: ['server', serverId] });
      queryClient.setQueryData(['server', serverId], result.server);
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
