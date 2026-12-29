import { useQuery } from '@tanstack/react-query';
import { apiFetch } from './client';

// Phase 1 replaces hand-written types with ones generated from /openapi/v1.json.
export interface SystemInfo {
  brand: string;
  version: string;
  environment: string;
  defaultCity: string;
  supportedLocales: string[];
  serverTimeUtc: string;
}

export const useSystemInfo = () =>
  useQuery({
    queryKey: ['system', 'info'],
    queryFn: () => apiFetch<SystemInfo>('/api/v1/system/info'),
    staleTime: 5 * 60_000,
  });
