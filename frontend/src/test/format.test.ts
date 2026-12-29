import { describe, expect, it } from 'vitest';
import i18n from '../i18n';
import { discountLabel, endsLabel, formatDistance } from '../lib/format';
import { clearFilters, toApiSaleSearch, toggleMulti, withCoordinates, withParam } from '../features/sales/searchParams';

const t = i18n.t.bind(i18n) as (key: string, options?: Record<string, unknown>) => string;

describe('format', () => {
  it('formats distances per locale', () => {
    expect(formatDistance(437, 'de')).toBe('440 m');
    expect(formatDistance(1234, 'de')).toBe('1,2 km');
    expect(formatDistance(1234, 'en')).toBe('1.2 km');
    expect(formatDistance(15_600, 'de')).toBe('16 km');
  });

  it('describes discounts', () => {
    expect(discountLabel({ discountMinPct: 20, discountMaxPct: 50, discountText: null }, t)).toBe('20–50 %');
    expect(discountLabel({ discountMinPct: null, discountMaxPct: 50, discountText: null }, t)).toBe('bis zu 50 %');
    expect(discountLabel({ discountMinPct: null, discountMaxPct: 30, discountText: '2. Teil −30 %' }, t)).toBe('2. Teil −30 %');
    expect(discountLabel({ discountMinPct: null, discountMaxPct: null, discountText: null }, t)).toBeNull();
  });

  it('describes remaining time with plurals', () => {
    const now = new Date('2026-12-27T12:00:00Z');
    expect(endsLabel(null, now, t)).toBe('Ohne Enddatum');
    expect(endsLabel('2026-12-27T13:00:00Z', now, t)).toBe('Endet in 1 Stunde');
    expect(endsLabel('2026-12-28T12:00:00Z', now, t)).toBe('Endet in 1 Tag');
    expect(endsLabel('2026-12-30T11:00:00Z', now, t)).toBe('Endet in 3 Tagen');
    expect(endsLabel('2026-12-26T12:00:00Z', now, t)).toBe('Beendet');
  });
});

describe('search params', () => {
  it('passes only known parameters to the API', () => {
    const params = new URLSearchParams('postcode=10115&saleTypes=flash&saleTypes=seasonal&foo=bar&endsWithinDays=0');
    expect(toApiSaleSearch(params)).toBe('postcode=10115&saleTypes=flash&saleTypes=seasonal');
  });

  it('toggles multi-value filters and resets paging', () => {
    const once = toggleMulti(new URLSearchParams('page=3'), 'brandIds', 'b1');
    expect(once.toString()).toBe('brandIds=b1');
    expect(toggleMulti(once, 'brandIds', 'b1').toString()).toBe('');
  });

  it('keeps location and sort when clearing filters', () => {
    const params = new URLSearchParams('postcode=10115&radiusKm=2&sort=discount&channel=online&brandIds=b1');
    expect(clearFilters(params).toString()).toBe('postcode=10115&radiusKm=2&sort=discount');
  });

  it('replaces a postcode with coordinates', () => {
    const next = withCoordinates(new URLSearchParams('postcode=10115&page=2'), 52.123456, 13.987654);
    expect(next.toString()).toBe('lat=52.12346&lng=13.98765');
    expect(withParam(next, 'page', '2').get('page')).toBe('2');
  });
});
