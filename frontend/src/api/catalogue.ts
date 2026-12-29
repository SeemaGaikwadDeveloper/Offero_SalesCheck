import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { toApiSaleSearch, toApiStoreSearch } from '../features/sales/searchParams';
import { ApiError, apiFetch } from './client';
import type { RetailerDetail, SaleDetail, SaleSearchResult, StoreDetail, StoreSearchResult } from './types';

const useLanguage = () => useTranslation().i18n.resolvedLanguage ?? 'de';

/** Don't retry 4xx responses – they won't get better. */
const retry = (failureCount: number, error: Error) =>
  !(error instanceof ApiError && error.status < 500) && failureCount < 2;

export function useSaleSearch(params: URLSearchParams, options: { enabled?: boolean } = {}) {
  const language = useLanguage();
  const key = params.toString();
  return useQuery({
    queryKey: ['sales', language, key],
    queryFn: () => apiFetch<SaleSearchResult>(`/api/v1/sales?${toApiSaleSearch(new URLSearchParams(key))}`),
    placeholderData: keepPreviousData,
    enabled: options.enabled ?? true,
    retry,
  });
}

export function useSale(id: string, near?: { lat: string; lng: string }) {
  const language = useLanguage();
  const qs = near ? `?${new URLSearchParams(near).toString()}` : '';
  return useQuery({
    queryKey: ['sale', language, id, qs],
    queryFn: () => apiFetch<SaleDetail>(`/api/v1/sales/${encodeURIComponent(id)}${qs}`),
    retry,
  });
}

export function useStoreSearch(params: URLSearchParams) {
  const key = params.toString();
  return useQuery({
    queryKey: ['stores', key],
    queryFn: () => apiFetch<StoreSearchResult>(`/api/v1/stores?${toApiStoreSearch(new URLSearchParams(key))}`),
    placeholderData: keepPreviousData,
    retry,
  });
}

export function useStore(id: string) {
  const language = useLanguage();
  return useQuery({
    queryKey: ['store', language, id],
    queryFn: () => apiFetch<StoreDetail>(`/api/v1/stores/${encodeURIComponent(id)}`),
    retry,
  });
}

export function useRetailer(slug: string) {
  return useQuery({
    queryKey: ['retailer', slug],
    queryFn: () => apiFetch<RetailerDetail>(`/api/v1/retailers/${encodeURIComponent(slug)}`),
    retry,
  });
}
