import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError, apiFetch, apiSend, resetCsrfToken } from './client';

export interface Me {
  id: string;
  email: string;
  displayName: string | null;
  preferredLocale: string;
  emailConfirmed: boolean;
  roles: string[];
}

export const isStaff = (me: Me | null | undefined) => !!me && (me.roles.includes('Admin') || me.roles.includes('Editor'));
export const isAdmin = (me: Me | null | undefined) => !!me && me.roles.includes('Admin');

/** The signed-in user, or null when anonymous. */
export function useMe() {
  return useQuery({
    queryKey: ['me'],
    queryFn: async () => {
      try {
        return await apiFetch<Me>('/api/v1/auth/me');
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) return null;
        throw error;
      }
    },
    staleTime: 60_000,
    retry: false,
  });
}

export function useLogin() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: { email: string; password: string; rememberMe?: boolean }) =>
      apiSend<Me>('POST', '/api/v1/auth/login', body),
    onSuccess: (me) => {
      resetCsrfToken();
      queryClient.setQueryData(['me'], me);
    },
  });
}

export function useLogout() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => apiSend<void>('POST', '/api/v1/auth/logout'),
    onSettled: () => {
      resetCsrfToken();
      queryClient.setQueryData(['me'], null);
      queryClient.removeQueries({ queryKey: ['admin'] });
      queryClient.removeQueries({ queryKey: ['account'] });
    },
  });
}
