import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useStoreSearch } from '../../api/catalogue';
import { ApiError } from '../../api/client';
import { LazyStoreMap } from '../../components/map/LazyStoreMap';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/States';
import { formatAddress, formatDistance } from '../../lib/format';
import { LocationControls } from '../sales/LocationControls';

export function StoresPage() {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const [params, setParams] = useSearchParams();
  const search = useStoreSearch(params);
  const result = search.data;
  const postcodeError =
    search.error instanceof ApiError && search.error.fieldError('postcode') ? t('location.postcodeUnknown') : undefined;
  const center = result && result.center.source !== 'city' ? result.center : undefined;

  return (
    <div className="flex flex-col gap-5">
      <h1 className="font-display text-3xl font-semibold">{t('stores.title')}</h1>
      <LocationControls
        key={params.get('postcode') ?? 'none'}
        params={params}
        onChange={(next) => setParams(next)}
        center={result?.center}
        postcodeError={postcodeError}
      />

      {search.isPending ? (
        <LoadingState />
      ) : search.isError && !postcodeError ? (
        <ErrorState onRetry={() => void search.refetch()} />
      ) : !result || result.items.length === 0 ? (
        <EmptyState title={t('stores.none')} />
      ) : (
        <div className="grid gap-5 lg:grid-cols-[1fr_1fr]">
          <LazyStoreMap
            className="h-80 lg:h-[32rem]"
            center={center ? { lat: center.lat, lng: center.lng } : undefined}
            points={result.items.map((s) => ({
              id: s.id, lat: s.lat, lng: s.lng, title: s.name, subtitle: formatAddress(s), href: `/stores/${s.id}`,
            }))}
          />
          <section aria-labelledby="store-list-heading">
            <h2 id="store-list-heading" className="mb-2 text-sm font-semibold text-ink-soft">
              {t('stores.count', { count: result.items.length })}
            </h2>
            <ul className="divide-y divide-line rounded-2xl border border-line bg-white">
              {result.items.map((s) => (
                <li key={s.id} className="flex items-center justify-between gap-3 px-4 py-3">
                  <div>
                    <Link to={`/stores/${s.id}`} className="font-medium hover:underline">{s.name}</Link>
                    <p className="text-sm text-ink-soft">{formatAddress(s)}</p>
                    <div className="mt-1 flex gap-2">
                      <Link to={`/retailers/${s.retailerSlug}`} className="text-xs text-coral-dark hover:underline">{s.retailerName}</Link>
                      {s.isSample && <SampleBadge />}
                    </div>
                  </div>
                  {s.distanceMeters != null && center && (
                    <span className="text-sm whitespace-nowrap text-ink-soft">{formatDistance(s.distanceMeters, locale)}</span>
                  )}
                </li>
              ))}
            </ul>
          </section>
        </div>
      )}
    </div>
  );
}
