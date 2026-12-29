import type { Discounted } from '../api/types';

type Translate = (key: string, options?: Record<string, unknown>) => string;

const HOUR_MS = 60 * 60 * 1000;
const DAY_MS = 24 * HOUR_MS;

/** "450 m", "1,2 km" (de) / "1.2 km" (en). */
export function formatDistance(meters: number, locale: string): string {
  if (meters < 1000) {
    const rounded = Math.max(10, Math.round(meters / 10) * 10);
    return `${new Intl.NumberFormat(locale).format(rounded)} m`;
  }
  const km = meters / 1000;
  return `${new Intl.NumberFormat(locale, { maximumFractionDigits: km < 10 ? 1 : 0 }).format(km)} km`;
}

/** "bis zu 50 %", "20–50 %", free text such as "2. Teil −30 %", or null when unknown. */
export function discountLabel(sale: Discounted, t: Translate): string | null {
  const { discountMinPct: min, discountMaxPct: max, discountText } = sale;
  if (discountText) return discountText;
  if (min != null && max != null && min !== max) return t('discount.range', { min, max });
  if (max != null) return t('discount.upTo', { max });
  if (min != null) return t('discount.from', { min });
  return null;
}

/** "Endet in 3 Tagen", "Endet in 5 Stunden", "Ohne Enddatum". */
export function endsLabel(endsAt: string | null, now: Date, t: Translate): string {
  if (!endsAt) return t('sale.noEnd');
  const remaining = new Date(endsAt).getTime() - now.getTime();
  if (remaining <= 0) return t('sale.ended');
  if (remaining < DAY_MS) return t('sale.endsInHours', { count: Math.max(1, Math.ceil(remaining / HOUR_MS)) });
  return t('sale.endsInDays', { count: Math.ceil(remaining / DAY_MS) });
}

/** Dates are shown in Berlin time regardless of the device's time zone. */
export function formatDate(iso: string, locale: string, withTime = false): string {
  return new Intl.DateTimeFormat(locale, {
    dateStyle: 'medium',
    ...(withTime ? { timeStyle: 'short' } : {}),
    timeZone: 'Europe/Berlin',
  }).format(new Date(iso));
}

export function formatAddress(store: { street: string; houseNumber: string | null; postcode: string; city: string }): string {
  return `${store.street}${store.houseNumber ? ` ${store.houseNumber}` : ''}, ${store.postcode} ${store.city}`;
}
