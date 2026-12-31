import { useEffect, type ReactNode } from 'react';
import { Navigate, Outlet, useLocation, type RouteObject } from 'react-router';
import { ApiError } from './api/client';
import { ErrorCode } from './domain/enums';
import { useMe } from './api/useMe';
import { MainNav } from './components/MainNav/MainNav';
import { errorText } from './i18n/errors';
import { t } from './i18n';
import { canAccess, initialScreen, screens, type Screen } from './navigation/screens';
import { Forbidden } from './pages/Forbidden/Forbidden';
import { Inbox } from './pages/Inbox/Inbox';
import { Login } from './pages/Login/Login';
import { Server } from './pages/Server/Server';
import { ServerNew } from './pages/ServerNew/ServerNew';
import { Servers } from './pages/Servers/Servers';
import { Sessions } from './pages/Sessions/Sessions';
import { Settings } from './pages/Settings/Settings';
import { AppShell } from './ui/AppShell/AppShell';

// Sin sesión (401 con code 13) lleva a /login y recuerda la ruta pedida para volver tras entrar.
function RequireSession({ children }: { children: ReactNode }) {
  const { error } = useMe();
  const location = useLocation();
  if (error instanceof ApiError && error.status === 401 && error.code === ErrorCode.Unauthenticated) {
    return <Navigate to="/login" replace state={{ from: location.pathname + location.search + location.hash }} />;
  }
  return children;
}

// Contenido del estado de error: título de la pestaña y mensaje genérico.
function MeError() {
  useEffect(() => {
    document.title = t('app.name');
  }, []);
  return (
    <>
      <h1>{t('app.name')}</h1>
      <p role="alert">{errorText(undefined)}</p>
    </>
  );
}

// Layout de las pantallas con sesión. Mientras `me` carga no se pinta nada; si falla sin 401, error genérico.
function SessionLayout() {
  const { data: me, isPending, isError } = useMe();
  if (isPending) return null;
  return (
    <AppShell nav={<MainNav />}>
      {isError && !me ? <MeError /> : <Outlet />}
    </AppShell>
  );
}

// `/` y las rutas desconocidas llevan a la pantalla inicial del rol.
function GoHome() {
  const { data: me } = useMe();
  const home = me && initialScreen(me.roles);
  return home ? <Navigate to={home.path} replace /> : null;
}

// Una pantalla de otro rol muestra «Sin permiso» sin cambiar la URL.
function RequireRole({ screen, children }: { screen: Screen; children: ReactNode }) {
  const { data: me } = useMe();
  if (!me) return null;
  return canAccess(screen, me.roles) ? children : <Forbidden />;
}

const guarded = (screen: Screen, page: ReactNode) => <RequireRole screen={screen}>{page}</RequireRole>;

/** Rutas del panel. */
export const routes: RouteObject[] = [
  { path: '/login', element: <Login /> },
  {
    element: (
      <RequireSession>
        <SessionLayout />
      </RequireSession>
    ),
    children: [
      { path: '/inbox', element: guarded(screens.inbox, <Inbox />) },
      // El alta es un diálogo sobre la lista: ruta hija, que la guarda del padre también cubre.
      { path: '/servers', element: guarded(screens.servers, <Servers />), children: [{ path: 'new', element: <ServerNew /> }] },
      { path: '/servers/:id', element: guarded(screens.servers, <Server />) },
      { path: '/sessions/*', element: guarded(screens.sessions, <Sessions />) },
      { path: '/settings', element: guarded(screens.settings, <Settings />) },
      { path: '*', element: <GoHome /> },
    ],
  },
];
