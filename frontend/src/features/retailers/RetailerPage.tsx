import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { useRetailer, useSaleSearch } from '../../api/catalogue';
import { ApiError } from '../../api/client';
import { LazyStoreMap } from '../../components/map/LazyStoreMap';
import { Chip } from '../../components/ui/Chip';
import { FavouriteButton } from '../../components/FavouriteButton';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/States';
import { formatAddress } from '../../lib/format';
import { NotFoundPage } from '../placeholder/NotFoundPage';
import { SaleCard } from '../sales/SaleCard';

export function RetailerPage() {
  const { slug = '' } = useParams();
  const { t } = useTranslation();
  const retailer = useRetailer(slug);
  const retailerId = retailer.data?.id;
  const salesParams = useMemo(
    () => new URLSearchParams(retailerId ? { retailerIds: retailerId, pageSize: '50' } : {}),
    [retailerId],
  );
  const sales = useSaleSearch(salesParams, { enabled: Boolean(retailerId) });

  if (retailer.isPending) return <LoadingState />;
  if (retailer.error instanceof ApiError && retailer.error.status === 404) return <NotFoundPage />;
  if (retailer.error || !retailer.data) return <ErrorState onRetry={() => void retailer.refetch()} />;

  const r = retailer.data;

  return (
    <div className="flex flex-col gap-6">
      <header className="flex flex-col gap-3 rounded-3xl border border-line bg-white p-6 sm:p-8">
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="font-display text-3xl font-semibold">{r.name}</h1>
          {r.isSample && <SampleBadge />}
          <span className="ml-auto"><FavouriteButton kind="retailers" id={r.id} name={r.name} /></span>
        </div>
        {r.description && <p className="max-w-2xl text-ink-soft">{r.description}</p>}
        <div className="flex flex-wrap items-center gap-2">
          {r.brands.map((b) => <Chip key={b.id}>{b.name}</Chip>)}
          {r.shipsToDe && <Chip>{t('retailer.shipsToDe')}</Chip>}
        </div>
        {r.websiteUrl && (
          <a href={r.websiteUrl} target="_blank" rel="noopener noreferrer nofollow" className="self-start text-sm font-semibold text-coral-dark hover:underline">
            {t('retailer.website')} ↗
          </a>
        )}
      </header>

      <section aria-labelledby="retailer-sales" className="flex flex-col gap-3">
        <h2 id="retailer-sales" className="font-display text-xl font-semibold">
          {t('retailer.activeSales')} ({r.activeSaleCount})
        </h2>
        {sales.isPending ? (
          <LoadingState />
        ) : !sales.data || sales.data.items.length === 0 ? (
          <EmptyState title={t('retailer.noSales')} />
        ) : (
          <ul className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
            {sales.data.items.map((sale) => (
              <li key={sale.id} className="flex [&>article]:flex-1">
                <SaleCard sale={sale} />
              </li>
            ))}
          </ul>
        )}
      </section>

      {r.stores.length > 0 && (
        <section aria-labelledby="retailer-stores" className="flex flex-col gap-3">
          <h2 id="retailer-stores" className="font-display text-xl font-semibold">
            {t('retailer.stores')} ({r.stores.length})
          </h2>
          <div className="grid gap-5 lg:grid-cols-2">
            <LazyStoreMap
              points={r.stores.map((s) => ({ id: s.id, lat: s.lat, lng: s.lng, title: s.name, subtitle: formatAddress(s), href: `/stores/${s.id}` }))}
            />
            <ul className="divide-y divide-line rounded-2xl border border-line bg-white">
              {r.stores.map((s) => (
                <li key={s.id} className="px-4 py-3">
                  <Link to={`/stores/${s.id}`} className="font-medium hover:underline">{s.name}</Link>
                  <p className="text-sm text-ink-soft">{formatAddress(s)}</p>
                </li>
              ))}
            </ul>
          </div>
        </section>
      )}
    </div>
  );
}
