import type { ReactNode } from 'react';
import { Navigate, useLocation, type RouteObject } from 'react-router';
import { ApiError } from './api/client';
import { ErrorCode } from './domain/enums';
import { useMe } from './api/useMe';
import { Home } from './pages/Home/Home';
import { Login } from './pages/Login/Login';

// Sin sesión (401 con code 13) lleva a /login y recuerda la ruta pedida para volver tras entrar.
function RequireSession({ children }: { children: ReactNode }) {
  const { error } = useMe();
  const location = useLocation();
  if (error instanceof ApiError && error.status === 401 && error.code === ErrorCode.Unauthenticated) {
    return <Navigate to="/login" replace state={{ from: location.pathname + location.search + location.hash }} />;
  }
  return children;
}

// Rutas del panel. Cualquier ruta aún sin pantalla muestra la página provisional.
export const routes: RouteObject[] = [
  { path: '/login', element: <Login /> },
  {
    path: '*',
    element: (
      <RequireSession>
        <Home />
      </RequireSession>
    ),
  },
];
