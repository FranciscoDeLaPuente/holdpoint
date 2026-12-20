import { useQuery } from '@tanstack/react-query';
import { api } from './client';

// Usuario de la sesión (GET /api/auth/me), compartido por toda la aplicación.
export function useMe() {
  return useQuery({ queryKey: ['me'], queryFn: api.me });
}
