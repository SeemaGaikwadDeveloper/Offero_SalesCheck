import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { Me } from './auth';
import { useMe } from './auth';
import { apiFetch, apiSend, resetCsrfToken } from './client';
import type { SaleType } from './types';

export type FavouriteKind = 'retailers' | 'brands' | 'stores';
export type AlertFrequency = 'instant' | 'dailyDigest';
export type AlertConsentState = 'none' | 'pending' | 'active';

export interface FavouriteRef {
  id: string;
  name: string;
  slug: string;
}

export interface FavouriteStore {
  id: string;
  name: string;
  retailerId: string;
  retailerName: string;
  street: string;
  houseNumber: string | null;
  postcode: string;
}

export interface Favourites {
  retailers: FavouriteRef[];
  brands: FavouriteRef[];
  stores: FavouriteStore[];
}

export interface AlertPreferences {
  emailEnabled: boolean;
  notifyNewSales: boolean;
  notifyEndingSoon: boolean;
  endingSoonHours: number;
  frequency: AlertFrequency;
  digestHour: number;
  minDiscountPct: number | null;
  homePostcode: string | null;
  radiusKm: number;
  includeOnline: boolean;
  categoryIds: string[];
  saleTypes: SaleType[];
  maxEmailsPerDay: number;
}

export interface AlertSettings {
  preferences: AlertPreferences;
  emailConfirmed: boolean;
  consent: AlertConsentState;
  consentSince: string | null;
  canReceive: boolean;
}

export interface ConsentRecord {
  purpose: 'emailAlerts';
  granted: boolean;
  source: 'settings' | 'doubleOptIn' | 'unsubscribeLink' | 'accountDeletion';
  policyVersion: string;
  createdAt: string;
}

export interface UnsubscribeInfo {
  maskedEmail: string;
  subscribed: boolean;
}

// ---------------------------------------------------------------- queries

/** The signed-in user's favourites; disabled (and undefined) when anonymous. */
export function useFavourites() {
  const { data: me } = useMe();
  return useQuery({
    queryKey: ['account', 'favourites', me?.id],
    queryFn: () => apiFetch<Favourites>('/api/v1/me/favourites'),
    enabled: !!me,
  });
}

export const useAlertSettings = (enabled = true) =>
  useQuery({ queryKey: ['account', 'alerts'], queryFn: () => apiFetch<AlertSettings>('/api/v1/me/alerts'), enabled });

export const useConsents = (enabled = true) =>
  useQuery({ queryKey: ['account', 'consents'], queryFn: () => apiFetch<ConsentRecord[]>('/api/v1/me/consents'), enabled });

export const useUnsubscribeInfo = (token: string | null) =>
  useQuery({
    queryKey: ['unsubscribe', token],
    queryFn: () => apiFetch<UnsubscribeInfo>(`/api/v1/notifications/unsubscribe?token=${encodeURIComponent(token ?? '')}`),
    enabled: !!token,
    retry: false,
  });

// ---------------------------------------------------------------- mutations

/** Account changes refresh the account queries. */
export function useAccountMutation<TArgs, TResult>(fn: (args: TArgs) => Promise<TResult>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['account'] });
    },
  });
}

export function useToggleFavourite() {
  return useAccountMutation(({ kind, id, on }: { kind: FavouriteKind; id: string; on: boolean }) =>
    apiSend<void>(on ? 'PUT' : 'DELETE', `/api/v1/me/favourites/${kind}/${id}`));
}

/** Sign-in effects shared by e-mail confirmation (which signs the user in). */
export function useSignedIn() {
  const queryClient = useQueryClient();
  return (me: Me) => {
    resetCsrfToken();
    queryClient.setQueryData(['me'], me);
  };
}

export const accountApi = {
  register: (body: { email: string; password: string; displayName: string | null; preferredLocale: string }) =>
    apiSend<{ status: string }>('POST', '/api/v1/auth/register', body),
  confirmEmail: (body: { userId: string; token: string }) => apiSend<Me>('POST', '/api/v1/auth/confirm-email', body),
  resendConfirmation: (email: string) => apiSend<{ status: string }>('POST', '/api/v1/auth/resend-confirmation', { email }),
  forgotPassword: (email: string) => apiSend<{ status: string }>('POST', '/api/v1/auth/forgot-password', { email }),
  resetPassword: (body: { userId: string; token: string; newPassword: string }) =>
    apiSend<void>('POST', '/api/v1/auth/reset-password', body),
  updateProfile: (body: { displayName: string | null; preferredLocale: string }) => apiSend<Me>('PATCH', '/api/v1/me', body),
  saveAlerts: (body: AlertPreferences) => apiSend<AlertSettings>('PUT', '/api/v1/me/alerts', body),
  setAlertsConsent: (granted: boolean) => apiSend<AlertSettings>('POST', '/api/v1/me/consents/email-alerts', { granted }),
  deleteAccount: (password: string) => apiSend<void>('DELETE', '/api/v1/me', { password }),
  confirmOptIn: (token: string) => apiSend<{ ok: boolean }>('POST', '/api/v1/notifications/optin/confirm', { token }),
  unsubscribe: (token: string) => apiSend<{ ok: boolean }>('POST', `/api/v1/notifications/unsubscribe?token=${encodeURIComponent(token)}`),
};
