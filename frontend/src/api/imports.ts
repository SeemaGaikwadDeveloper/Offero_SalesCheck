import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { type Paged, qs, type SaleStatus } from './admin';
import { apiFetch, apiSend } from './client';

export type ImportRunStatus = 'running' | 'succeeded' | 'partial' | 'failed';
export type ImportTrigger = 'schedule' | 'manual';
export type ImportItemOutcome = 'created' | 'updated' | 'unchanged' | 'duplicate' | 'skipped' | 'failed';
export type DuplicateStatus = 'open' | 'merged' | 'dismissed';

export interface ConnectorInfo {
  type: string;
  displayName: string;
  capabilities: string[];
  configurationSchema: unknown;
  exampleConfiguration: Record<string, unknown>;
}

export interface DataSourceListItem {
  id: string;
  name: string;
  connectorType: string;
  retailerId: string;
  retailerName: string;
  isEnabled: boolean;
  autoPublish: boolean;
  scheduleCron: string | null;
  isSample: boolean;
  termsReviewedAt: string | null;
  lastRunAt: string | null;
  lastSuccessAt: string | null;
  lastRunStatus: ImportRunStatus | null;
}

export interface DataSourceDetail {
  id: string;
  name: string;
  connectorType: string;
  retailerId: string;
  retailerName: string;
  configuration: Record<string, unknown>;
  scheduleCron: string | null;
  isEnabled: boolean;
  autoPublish: boolean;
  expireWhenMissing: boolean;
  termsReviewedAt: string | null;
  termsReviewedByEmail: string | null;
  termsNotes: string | null;
  complianceOk: boolean;
  isSample: boolean;
  lastRunAt: string | null;
  lastSuccessAt: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface DataSourceInput {
  name: string;
  connectorType: string;
  retailerId: string;
  configuration: Record<string, unknown>;
  scheduleCron: string | null;
  isEnabled: boolean;
  autoPublish: boolean;
  expireWhenMissing: boolean;
  termsReviewed: boolean;
  termsNotes: string | null;
}

export interface ImportRunListItem {
  id: string;
  dataSourceId: string;
  dataSourceName: string;
  trigger: ImportTrigger;
  status: ImportRunStatus;
  startedAt: string;
  finishedAt: string | null;
  itemsSeen: number;
  itemsCreated: number;
  itemsUpdated: number;
  itemsUnchanged: number;
  itemsDuplicate: number;
  itemsSkipped: number;
  itemsFailed: number;
  salesExpired: number;
  message: string | null;
}

export interface ImportItem {
  id: number;
  externalRef: string;
  sourceUrl: string;
  outcome: ImportItemOutcome;
  saleId: string | null;
  saleTitle: string | null;
  fetchedAt: string;
  payload: unknown;
}

export interface ImportError {
  id: number;
  externalRef: string | null;
  severity: 'warning' | 'error';
  code: string;
  message: string;
  at: string;
}

export interface ImportRunDetail {
  run: ImportRunListItem;
  items: ImportItem[];
  errors: ImportError[];
}

export interface ImportTriggerResult {
  jobId: string | null;
  runId: string | null;
}

export interface DuplicateSaleRef {
  id: string;
  title: string;
  retailerId: string;
  retailerName: string;
  status: SaleStatus;
  startsAt: string;
  endsAt: string | null;
  discountMinPct: number | null;
  discountMaxPct: number | null;
  sourceUrl: string;
  dataSourceName: string | null;
  isSample: boolean;
}

export interface DuplicateCandidate {
  id: string;
  score: number;
  reason: string;
  status: DuplicateStatus;
  createdAt: string;
  resolvedAt: string | null;
  sale: DuplicateSaleRef;
  existing: DuplicateSaleRef;
}

// ---------------------------------------------------------------- queries (keys under 'admin' so admin mutations refresh them)

export const useConnectors = () =>
  useQuery({ queryKey: ['admin', 'connectors'], queryFn: () => apiFetch<ConnectorInfo[]>('/api/v1/admin/connectors'), staleTime: 10 * 60_000 });

export const useDataSources = () =>
  useQuery({ queryKey: ['admin', 'data-sources'], queryFn: () => apiFetch<DataSourceListItem[]>('/api/v1/admin/data-sources') });

export const useDataSource = (id: string | undefined) =>
  useQuery({
    queryKey: ['admin', 'data-source', id],
    queryFn: () => apiFetch<DataSourceDetail>(`/api/v1/admin/data-sources/${id}`),
    enabled: !!id,
  });

export const useImportRuns = (params: { dataSourceId?: string; status?: string; page?: number; pageSize?: number }, enabled = true) =>
  useQuery({
    queryKey: ['admin', 'import-runs', params],
    queryFn: () => apiFetch<Paged<ImportRunListItem>>(`/api/v1/admin/import-runs${qs({ pageSize: 20, ...params })}`),
    placeholderData: keepPreviousData,
    enabled,
    // Runs started with "run now" finish in the worker; poll while one is still running.
    refetchInterval: (query) => (query.state.data?.items.some((r) => r.status === 'running') ? 3000 : false),
  });

export const useImportRun = (id: string | undefined) =>
  useQuery({
    queryKey: ['admin', 'import-run', id],
    queryFn: () => apiFetch<ImportRunDetail>(`/api/v1/admin/import-runs/${id}`),
    enabled: !!id,
    refetchInterval: (query) => (query.state.data?.run.status === 'running' ? 3000 : false),
  });

export const useDuplicates = (params: { status?: DuplicateStatus; page?: number }) =>
  useQuery({
    queryKey: ['admin', 'duplicates', params],
    queryFn: () => apiFetch<Paged<DuplicateCandidate>>(`/api/v1/admin/duplicates${qs({ ...params, pageSize: 20 })}`),
    placeholderData: keepPreviousData,
  });

export const useDuplicateCount = () =>
  useQuery({ queryKey: ['admin', 'duplicates', 'count'], queryFn: () => apiFetch<{ open: number }>('/api/v1/admin/duplicates/count') });

// ---------------------------------------------------------------- mutations (wrap with useAdminMutation)

export const importsApi = {
  saveDataSource: ({ id, input }: { id?: string; input: DataSourceInput }) =>
    id
      ? apiSend<DataSourceDetail>('PUT', `/api/v1/admin/data-sources/${id}`, input)
      : apiSend<DataSourceDetail>('POST', '/api/v1/admin/data-sources', input),
  deleteDataSource: (id: string) => apiSend<void>('DELETE', `/api/v1/admin/data-sources/${id}`),
  runDataSource: (id: string) => apiSend<ImportTriggerResult>('POST', `/api/v1/admin/data-sources/${id}/run`),
  dismissDuplicate: (id: string) => apiSend<DuplicateCandidate>('POST', `/api/v1/admin/duplicates/${id}/dismiss`),
  mergeDuplicate: ({ id, keepSaleId }: { id: string; keepSaleId: string }) =>
    apiSend<DuplicateCandidate>('POST', `/api/v1/admin/duplicates/${id}/merge`, { keepSaleId }),
};
