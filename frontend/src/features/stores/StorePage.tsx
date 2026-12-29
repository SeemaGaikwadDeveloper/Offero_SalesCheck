import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { useStore } from '../../api/catalogue';
import { ApiError } from '../../api/client';
import { LazyStoreMap } from '../../components/map/LazyStoreMap';
import { FavouriteButton } from '../../components/FavouriteButton';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/States';
import { formatAddress } from '../../lib/format';
import { NotFoundPage } from '../placeholder/NotFoundPage';
import { SaleCard } from '../sales/SaleCard';

export function StorePage() {
  const { id = '' } = useParams();
  const { t } = useTranslation();
  const { data, error, isPending, refetch } = useStore(id);

  if (isPending) return <LoadingState />;
  if (error instanceof ApiError && error.status === 404) return <NotFoundPage />;
  if (error || !data) return <ErrorState onRetry={() => void refetch()} />;

  const { store, phone, sales } = data;
  const osm = `https://www.openstreetmap.org/?mlat=${store.lat}&mlon=${store.lng}#map=18/${store.lat}/${store.lng}`;

  return (
    <div className="flex flex-col gap-6">
      <header className="flex flex-col gap-2">
        <Link to={`/retailers/${store.retailerSlug}`} className="text-sm font-semibold tracking-wide text-ink-soft uppercase hover:underline">
          {store.retailerName}
        </Link>
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="font-display text-3xl font-semibold">{store.name}</h1>
          <FavouriteButton kind="stores" id={store.id} name={store.name} />
        </div>
        {store.isSample && <div><SampleBadge /></div>}
      </header>

      <div className="grid gap-5 lg:grid-cols-[1fr_320px]">
        <LazyStoreMap points={[{ id: store.id, lat: store.lat, lng: store.lng, title: store.name, subtitle: formatAddress(store) }]} />
        <address className="flex flex-col gap-2 rounded-2xl border border-line bg-white p-5 not-italic">
          <span className="text-xs font-semibold text-ink-soft uppercase">{t('stores.address')}</span>
          <span>{formatAddress(store)}</span>
          {phone && <a href={`tel:${phone}`} className="hover:underline">{phone}</a>}
          <a href={osm} target="_blank" rel="noopener noreferrer" className="text-sm font-medium text-coral-dark hover:underline">
            {t('stores.openInOsm')} ↗
          </a>
        </address>
      </div>

      <section aria-labelledby="store-sales" className="flex flex-col gap-3">
        <h2 id="store-sales" className="font-display text-xl font-semibold">{t('stores.salesHere')}</h2>
        {sales.length === 0 ? (
          <EmptyState title={t('stores.noSales')} />
        ) : (
          <ul className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
            {sales.map((sale) => (
              <li key={sale.id} className="flex [&>article]:flex-1">
                <SaleCard sale={sale} />
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}
