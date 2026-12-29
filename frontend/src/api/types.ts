// Mirrors the Offero API (see /openapi/v1.json). Hand-written for now; can be generated later.

export type SaleType = 'seasonal' | 'midSeason' | 'clearance' | 'flash' | 'other';
export type SaleChannel = 'online' | 'inStore' | 'both';
export type SaleSort = 'endingSoon' | 'discount' | 'newest' | 'distance';

export const saleTypes: SaleType[] = ['seasonal', 'midSeason', 'clearance', 'flash', 'other'];
export const saleSorts: SaleSort[] = ['endingSoon', 'discount', 'newest', 'distance'];

export interface NamedRef {
  id: string;
  name: string;
  slug: string;
}

export interface RetailerRef extends NamedRef {
  logoUrl: string | null;
}

export interface CategoryRef {
  id: string;
  slug: string;
  name: string;
}

export interface FacetCount {
  key: string;
  label: string;
  count: number;
}

export interface SearchCenter {
  lat: number;
  lng: number;
  radiusKm: number | null;
  source: 'coordinates' | 'postcode' | 'city';
  label: string | null;
}

export interface Discounted {
  discountMinPct: number | null;
  discountMaxPct: number | null;
  discountText: string | null;
}

export interface SaleListItem extends Discounted {
  id: string;
  title: string;
  retailer: RetailerRef;
  saleType: SaleType;
  channel: SaleChannel;
  startsAt: string;
  endsAt: string | null;
  distanceMeters: number | null;
  lastCheckedAt: string;
  isSample: boolean;
  brands: NamedRef[];
  categories: CategoryRef[];
}

export interface SaleFacets {
  saleTypes: FacetCount[];
  channels: FacetCount[];
  retailers: FacetCount[];
  brands: FacetCount[];
  categories: FacetCount[];
}

export interface SaleSearchResult {
  items: SaleListItem[];
  page: number;
  pageSize: number;
  total: number;
  center: SearchCenter;
  facets: SaleFacets;
}

export interface StoreSummary {
  id: string;
  name: string;
  retailerId: string;
  retailerName: string;
  retailerSlug: string;
  street: string;
  houseNumber: string | null;
  postcode: string;
  city: string;
  lat: number;
  lng: number;
  distanceMeters: number | null;
  isSample: boolean;
}

export interface SaleDetail extends Discounted {
  id: string;
  title: string;
  description: string | null;
  language: string;
  retailer: RetailerRef;
  saleType: SaleType;
  channel: SaleChannel;
  startsAt: string;
  endsAt: string | null;
  appliesToAllStores: boolean;
  sourceUrl: string;
  lastCheckedAt: string;
  publishedAt: string | null;
  isSample: boolean;
  brands: NamedRef[];
  categories: CategoryRef[];
  stores: StoreSummary[];
}

export interface StoreSearchResult {
  items: StoreSummary[];
  center: SearchCenter;
}

export interface StoreDetail {
  store: StoreSummary;
  phone: string | null;
  sales: SaleListItem[];
}

export interface RetailerDetail {
  id: string;
  name: string;
  slug: string;
  websiteUrl: string | null;
  logoUrl: string | null;
  description: string | null;
  shipsToDe: boolean;
  isSample: boolean;
  activeSaleCount: number;
  brands: NamedRef[];
  stores: StoreSummary[];
}
