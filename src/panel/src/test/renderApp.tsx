// Ayudante de las pruebas: monta el panel con un router en memoria y un fetch simulado.
import { render } from '@testing-library/react';
import { QueryClientProvider } from '@tanstack/react-query';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { vi } from 'vitest';
import { createQueryClient } from '../api/queryClient';
import { routes } from '../routes';

export type FakeRequest = { method: string; path: string; body: unknown };
export type FakeHandler = (req: FakeRequest) => Response | Promise<Response>;

export function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

export function problem(status: number, code: number, codeDesc: string): Response {
  return new Response(
    JSON.stringify({ type: 'about:blank', title: codeDesc, status, code, codeDesc }),
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  );
}

// Sustituye fetch por uno que llama a `handler` con el método, la ruta y el cuerpo JSON.
export function stubFetch(handler: FakeHandler) {
  const mock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
    const method = (init?.method ?? (input instanceof Request ? input.method : 'GET')).toUpperCase();
    const rawBody = init?.body ?? (input instanceof Request ? await input.text() : undefined);
    let body: unknown = rawBody;
    if (typeof rawBody === 'string' && rawBody.length > 0) {
      try {
        body = JSON.parse(rawBody);
      } catch {
        body = rawBody;
      }
    }
    return handler({ method, path: new URL(url, 'http://localhost').pathname, body });
  });
  vi.stubGlobal('fetch', mock);
  return mock;
}

export function renderApp(path: string) {
  const router = createMemoryRouter(routes, { initialEntries: [path] });
  // El mismo cliente que main.tsx: un 401 con Unauthenticated lleva a /login con la ruta pedida.
  const queryClient = createQueryClient(() => {
    const { pathname, search, hash } = router.state.location;
    if (pathname !== '/login') void router.navigate('/login', { replace: true, state: { from: pathname + search + hash } });
  });
  const view = render(
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  );
  return { router, ...view };
}
