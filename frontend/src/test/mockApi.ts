import { vi } from 'vitest';
import type { SaleDetail, SaleListItem, SaleSearchResult } from '../api/types';

type Handler = (url: URL, init?: RequestInit) => unknown;

export const systemInfo = {
  brand: 'Offero',
  version: '0.1.0',
  environment: 'Development',
  defaultCity: 'berlin',
  supportedLocales: ['de', 'en'],
  serverTimeUtc: '2026-12-27T10:00:00Z',
};

const inDays = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString();

export function saleItem(overrides: Partial<SaleListItem> = {}): SaleListItem {
  return {
    id: '00000000-0000-7000-8000-000000000051',
    title: 'Winterschlussverkauf',
    retailer: { id: 'r1', name: 'Nordlicht Mode', slug: 'nordlicht-mode', logoUrl: null },
    saleType: 'seasonal',
    channel: 'inStore',
    discountMinPct: null,
    discountMaxPct: 50,
    discountText: null,
    startsAt: inDays(-2),
    endsAt: inDays(3),
    distanceMeters: 1234,
    lastCheckedAt: inDays(0),
    isSample: true,
    brands: [],
    categories: [],
    ...overrides,
  };
}

export function searchResult(items: SaleListItem[], overrides: Partial<SaleSearchResult> = {}): SaleSearchResult {
  return {
    items,
    page: 1,
    pageSize: 20,
    total: items.length,
    center: { lat: 52.52, lng: 13.405, radiusKm: null, source: 'city', label: 'Berlin' },
    facets: {
      saleTypes: [{ key: 'seasonal', label: 'seasonal', count: items.length }],
      channels: [],
      retailers: [{ key: 'r1', label: 'Nordlicht Mode', count: items.length }],
      brands: [],
      categories: [],
    },
    ...overrides,
  };
}

export function saleDetail(overrides: Partial<SaleDetail> = {}): SaleDetail {
  const { distanceMeters: _distance, ...item } = saleItem();
  return {
    ...item,
    description: 'Reduzierte Mäntel.',
    language: 'de',
    appliesToAllStores: true,
    sourceUrl: 'https://example.com/sample/nordlicht-mode/sale-1',
    publishedAt: inDays(-2),
    stores: [
      {
        id: 's1', name: 'Nordlicht Mode Alexanderplatz', retailerId: 'r1', retailerName: 'Nordlicht Mode',
        retailerSlug: 'nordlicht-mode', street: 'Alexanderplatz', houseNumber: '9', postcode: '10178', city: 'Berlin',
        lat: 52.5219, lng: 13.4132, distanceMeters: null, isSample: true,
      },
    ],
    ...overrides,
  };
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': status >= 400 ? 'application/problem+json' : 'application/json' },
  });

/**
 * Stubs fetch with path-based handlers. A handler may return a Response (for errors)
 * or any value (sent as JSON). Unmatched API paths return an empty search result.
 */
export function mockApi(handlers: Record<string, Handler> = {}) {
  const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = new URL(String(input), 'http://localhost');
    for (const [path, handler] of Object.entries(handlers)) {
      if (url.pathname === path) {
        const body = handler(url, init);
        return body instanceof Response ? body : json(body);
      }
    }
    if (url.pathname === '/api/v1/system/info') return json(systemInfo);
    if (url.pathname === '/api/v1/sales') return json(searchResult([]));
    return json({ title: 'Not found', status: 404 }, 404);
  });
  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

export const problem = (status: number, errors?: Record<string, string[]>) => json({ status, title: 'Problem', errors }, status);
