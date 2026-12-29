import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import { type Location, MemoryRouter, useLocation, useRoutes } from 'react-router';
import { routes } from '../app/routes';

/**
 * Renders the app's routes inside a MemoryRouter.
 *
 * The data router (createMemoryRouter) builds a fetch `Request` per navigation,
 * and Node's undici rejects jsdom's AbortSignal — so tests use the declarative
 * router with the same route table instead.
 */
export function renderApp(path = '/') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const location: { current: Location | null } = { current: null };

  function AppRoutes() {
    location.current = useLocation();
    return useRoutes(routes);
  }

  const result = render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[path]}>
        <AppRoutes />
      </MemoryRouter>
    </QueryClientProvider>,
  );

  return { location, ...result };
}
