import { MutationCache, QueryCache, QueryClient } from '@tanstack/react-query';
import { ErrorCode } from '../domain/enums';
import { ApiError } from './client';

function isUnauthenticated(error: unknown) {
  return error instanceof ApiError && error.status === 401 && error.code === ErrorCode.Unauthenticated;
}

/**
 * Cliente de consultas del panel: un 401 con Unauthenticated, en una consulta o en una mutación,
 * llama a `onUnauthenticated` (lleva a /login con la ruta pedida). El login da code 1, no 13.
 * @param onUnauthenticated - Acción al perder la sesión.
 * @returns El cliente de TanStack Query configurado.
 */
export function createQueryClient(onUnauthenticated: () => void): QueryClient {
  const handle = (error: unknown) => {
    if (isUnauthenticated(error)) onUnauthenticated();
  };
  return new QueryClient({
    queryCache: new QueryCache({ onError: handle }),
    mutationCache: new MutationCache({ onError: handle }),
    defaultOptions: { queries: { retry: (count, error) => !(error instanceof ApiError) && count < 2 } },
  });
}
