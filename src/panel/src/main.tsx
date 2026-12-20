import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { QueryClientProvider } from '@tanstack/react-query';
import { createBrowserRouter, RouterProvider } from 'react-router';
import { createQueryClient } from './api/queryClient';
import { routes } from './routes';
import './styles/tokens.css';
import './styles/base.css';

const router = createBrowserRouter(routes);

// Un 401 con Unauthenticated en cualquier petición lleva a /login, con la ruta pedida para volver.
const queryClient = createQueryClient(() => {
  const { pathname, search, hash } = router.state.location;
  if (pathname !== '/login') void router.navigate('/login', { replace: true, state: { from: pathname + search + hash } });
});

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  </StrictMode>,
);
