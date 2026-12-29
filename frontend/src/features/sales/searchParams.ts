/**
 * The URL is the single source of truth for search state, so results are shareable and
 * survive reloads. These helpers translate UI params into API query strings.
 */

const locationKeys = ['city', 'postcode', 'lat', 'lng', 'radiusKm'] as const;
const saleScalarKeys = [...locationKeys, 'q', 'channel', 'includeOnline', 'minDiscount', 'sort', 'page'] as const;
export const multiKeys = ['saleTypes', 'retailerIds', 'brandIds', 'categoryIds'] as const;
export type MultiKey = (typeof multiKeys)[number];

const DAY_MS = 24 * 60 * 60 * 1000;

/** UI → API. `endsWithinDays` (UI) becomes an absolute `endsBefore` at request time. */
export function toApiSaleSearch(params: URLSearchParams, now: Date = new Date()): string {
  const out = new URLSearchParams();
  for (const key of saleScalarKeys) {
    const value = params.get(key);
    if (value) out.set(key, value);
  }
  for (const key of multiKeys) {
    for (const value of params.getAll(key)) if (value) out.append(key, value);
  }
  const days = Number(params.get('endsWithinDays'));
  if (Number.isFinite(days) && days > 0) {
    out.set('endsBefore', new Date(now.getTime() + days * DAY_MS).toISOString());
  }
  return out.toString();
}

export function toApiStoreSearch(params: URLSearchParams): string {
  const out = new URLSearchParams();
  for (const key of [...locationKeys, 'retailerId'] as const) {
    const value = params.get(key);
    if (value) out.set(key, value);
  }
  return out.toString();
}

/** Copy with `key` set (or removed when value is null/empty). Any change except paging resets the page. */
export function withParam(params: URLSearchParams, key: string, value: string | null): URLSearchParams {
  const next = new URLSearchParams(params);
  if (value === null || value === '') next.delete(key);
  else next.set(key, value);
  if (key !== 'page') next.delete('page');
  return next;
}

export function toggleMulti(params: URLSearchParams, key: MultiKey, value: string): URLSearchParams {
  const next = new URLSearchParams(params);
  const values = next.getAll(key);
  next.delete(key);
  const updated = values.includes(value) ? values.filter((v) => v !== value) : [...values, value];
  for (const v of updated) next.append(key, v);
  next.delete('page');
  return next;
}

export function withPostcode(params: URLSearchParams, postcode: string): URLSearchParams {
  const next = withParam(params, 'postcode', postcode);
  next.delete('lat');
  next.delete('lng');
  return next;
}

export function withCoordinates(params: URLSearchParams, lat: number, lng: number): URLSearchParams {
  const next = new URLSearchParams(params);
  next.set('lat', lat.toFixed(5));
  next.set('lng', lng.toFixed(5));
  next.delete('postcode');
  next.delete('page');
  return next;
}

export function withoutLocation(params: URLSearchParams): URLSearchParams {
  const next = new URLSearchParams(params);
  for (const key of ['postcode', 'lat', 'lng', 'radiusKm', 'page']) next.delete(key);
  return next;
}

export function hasPointLocation(params: URLSearchParams): boolean {
  return params.has('postcode') || (params.has('lat') && params.has('lng'));
}

/** Number of active filters (location and sort excluded), for the mobile "Filter (n)" button. */
export function activeFilterCount(params: URLSearchParams): number {
  let count = 0;
  for (const key of multiKeys) count += params.getAll(key).length;
  for (const key of ['channel', 'minDiscount', 'endsWithinDays', 'q']) if (params.get(key)) count++;
  if (params.get('includeOnline') === 'false') count++;
  return count;
}

export function clearFilters(params: URLSearchParams): URLSearchParams {
  const next = new URLSearchParams();
  for (const key of [...locationKeys, 'sort']) {
    const value = params.get(key);
    if (value) next.set(key, value);
  }
  return next;
}
