import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiFetch, apiSend } from './client';
import type { CategoryRef, NamedRef, SaleChannel, SaleType } from './types';

export type SaleStatus = 'draft' | 'pendingReview' | 'published' | 'rejected' | 'expired' | 'removed';
export const saleStatuses: SaleStatus[] = ['draft', 'pendingReview', 'published', 'rejected', 'expired', 'removed'];
export type RetailerStatus = 'active' | 'hidden';
export type StoreStatus = 'active' | 'closed' | 'hidden';

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface AdminRetailer {
  id: string;
  name: string;
  slug: string;
  websiteUrl: string | null;
  logoUrl: string | null;
  description: string | null;
  shipsToDe: boolean;
  status: RetailerStatus;
  isSample: boolean;
  storeCount: number;
  saleCount: number;
  brands: NamedRef[];
  updatedAt: string;
}

export interface RetailerInput {
  name: string;
  slug: string;
  websiteUrl: string | null;
  logoUrl: string | null;
  description: string | null;
  shipsToDe: boolean;
  status: RetailerStatus;
  brandIds: string[];
}

export interface AdminBrand {
  id: string;
  name: string;
  slug: string;
  websiteUrl: string | null;
  isSample: boolean;
  updatedAt: string;
}

export interface BrandInput {
  name: string;
  slug: string;
  websiteUrl: string | null;
}

export interface AdminStore {
  id: string;
  retailerId: string;
  retailerName: string;
  name: string;
  street: string;
  houseNumber: string | null;
  postcode: string;
  citySlug: string;
  city: string;
  lat: number;
  lng: number;
  phone: string | null;
  status: StoreStatus;
  isSample: boolean;
  updatedAt: string;
}

export interface StoreInput {
  retailerId: string;
  name: string;
  street: string;
  houseNumber: string | null;
  postcode: string;
  citySlug: string | null;
  lat: number | null;
  lng: number | null;
  phone: string | null;
  status: StoreStatus;
}

export interface SaleTranslation {
  locale: string;
  title: string;
  description: string | null;
}

export interface SaleInput {
  retailerId: string;
  title: string;
  description: string | null;
  language: 'de' | 'en';
  translations: SaleTranslation[];
  saleType: SaleType;
  channel: SaleChannel;
  discountMinPct: number | null;
  discountMaxPct: number | null;
  discountText: string | null;
  startsAt: string;
  endsAt: string | null;
  appliesToAllStores: boolean;
  storeIds: string[];
  brandIds: string[];
  categoryIds: string[];
  sourceUrl: string;
}

export interface AdminSaleListItem {
  id: string;
  title: string;
  retailerId: string;
  retailerName: string;
  status: SaleStatus;
  saleType: SaleType;
  channel: SaleChannel;
  discountMaxPct: number | null;
  startsAt: string;
  endsAt: string | null;
  isSample: boolean;
  updatedAt: string;
}

export interface AdminSaleDetail extends Omit<SaleInput, 'language'> {
  id: string;
  retailerName: string;
  language: string;
  status: SaleStatus;
  reviewNote: string | null;
  isVisibleNow: boolean;
  isSample: boolean;
  dataSourceId: string | null;
  lastCheckedAt: string;
  publishedAt: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface SaleStatusCount {
  status: SaleStatus;
  count: number;
}

export interface AuditEntry {
  id: number;
  at: string;
  actorUserId: string | null;
  actorEmail: string | null;
  action: 'create' | 'update' | 'delete';
  entityType: string;
  entityId: string;
  changes: string | null;
}

export interface GeocodeResult {
  lat: number;
  lng: number;
  displayName: string | null;
}

export const qs = (params: Record<string, string | number | boolean | null | undefined>) => {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) if (value !== undefined && value !== null && value !== '') search.set(key, String(value));
  const text = search.toString();
  return text ? `?${text}` : '';
};

// ---------------------------------------------------------------- queries

export const useAdminRetailers = (q?: string) =>
  useQuery({ queryKey: ['admin', 'retailers', q ?? ''], queryFn: () => apiFetch<AdminRetailer[]>(`/api/v1/admin/retailers${qs({ q })}`) });

export const useAdminBrands = () =>
  useQuery({ queryKey: ['admin', 'brands'], queryFn: () => apiFetch<AdminBrand[]>('/api/v1/admin/brands') });

export const useAdminStores = (retailerId?: string) =>
  useQuery({
    queryKey: ['admin', 'stores', retailerId ?? ''],
    queryFn: () => apiFetch<AdminStore[]>(`/api/v1/admin/stores${qs({ retailerId })}`),
  });

export const useAdminSales = (params: { status?: string; q?: string; retailerId?: string; page?: number }) =>
  useQuery({
    queryKey: ['admin', 'sales', params],
    queryFn: () => apiFetch<Paged<AdminSaleListItem>>(`/api/v1/admin/sales${qs({ ...params, pageSize: 25 })}`),
    placeholderData: keepPreviousData,
  });

export const useAdminSale = (id: string | undefined) =>
  useQuery({
    queryKey: ['admin', 'sale', id],
    queryFn: () => apiFetch<AdminSaleDetail>(`/api/v1/admin/sales/${id}`),
    enabled: !!id,
  });

export const useSaleStats = () =>
  useQuery({ queryKey: ['admin', 'stats'], queryFn: () => apiFetch<SaleStatusCount[]>('/api/v1/admin/sales/stats') });

export const useAuditLog = (params: { entityType?: string; entityId?: string; page?: number }, enabled = true) =>
  useQuery({
    queryKey: ['admin', 'audit', params],
    queryFn: () => apiFetch<Paged<AuditEntry>>(`/api/v1/admin/audit-log${qs({ ...params, pageSize: 50 })}`),
    placeholderData: keepPreviousData,
    enabled,
  });

export const useCategories = (language: string) =>
  useQuery({ queryKey: ['categories', language], queryFn: () => apiFetch<CategoryRef[]>('/api/v1/categories'), staleTime: 10 * 60_000 });

// ---------------------------------------------------------------- mutations

/** Any admin change invalidates all admin queries (lists, counts, audit log) and public search results. */
export function useAdminMutation<TArgs, TResult>(fn: (args: TArgs) => Promise<TResult>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['admin'] });
      await queryClient.invalidateQueries({ queryKey: ['sales'] });
    },
  });
}

export const adminApi = {
  saveRetailer: ({ id, input }: { id?: string; input: RetailerInput }) =>
    id ? apiSend<AdminRetailer>('PUT', `/api/v1/admin/retailers/${id}`, input) : apiSend<AdminRetailer>('POST', '/api/v1/admin/retailers', input),
  deleteRetailer: (id: string) => apiSend<void>('DELETE', `/api/v1/admin/retailers/${id}`),
  saveBrand: ({ id, input }: { id?: string; input: BrandInput }) =>
    id ? apiSend<AdminBrand>('PUT', `/api/v1/admin/brands/${id}`, input) : apiSend<AdminBrand>('POST', '/api/v1/admin/brands', input),
  deleteBrand: (id: string) => apiSend<void>('DELETE', `/api/v1/admin/brands/${id}`),
  saveStore: ({ id, input }: { id?: string; input: StoreInput }) =>
    id ? apiSend<AdminStore>('PUT', `/api/v1/admin/stores/${id}`, input) : apiSend<AdminStore>('POST', '/api/v1/admin/stores', input),
  deleteStore: (id: string) => apiSend<void>('DELETE', `/api/v1/admin/stores/${id}`),
  geocode: (address: { street: string; houseNumber: string | null; postcode: string; city: string | null }) =>
    apiSend<GeocodeResult>('POST', '/api/v1/admin/geocode', address),
  saveSale: ({ id, input }: { id?: string; input: SaleInput }) =>
    id ? apiSend<AdminSaleDetail>('PUT', `/api/v1/admin/sales/${id}`, input) : apiSend<AdminSaleDetail>('POST', '/api/v1/admin/sales', input),
  submitSale: (id: string) => apiSend<AdminSaleDetail>('POST', `/api/v1/admin/sales/${id}/submit`),
  approveSale: (id: string) => apiSend<AdminSaleDetail>('POST', `/api/v1/admin/sales/${id}/approve`),
  rejectSale: ({ id, note }: { id: string; note: string }) => apiSend<AdminSaleDetail>('POST', `/api/v1/admin/sales/${id}/reject`, { note }),
  unpublishSale: (id: string) => apiSend<AdminSaleDetail>('POST', `/api/v1/admin/sales/${id}/unpublish`),
  removeSale: (id: string) => apiSend<AdminSaleDetail>('DELETE', `/api/v1/admin/sales/${id}`),
};
