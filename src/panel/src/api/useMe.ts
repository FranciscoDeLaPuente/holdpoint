import { useQuery } from '@tanstack/react-query';
import { api } from './client';

// Usuario de la sesión (GET /api/auth/me), compartido por toda la aplicación. Con la consulta en error no se
// reintenta al montar otro componente: si no, cada observador nuevo la volvería a pedir en bucle.
export function useMe() {
  return useQuery({ queryKey: ['me'], queryFn: api.me, retryOnMount: false });
}
