import { useTranslation } from 'react-i18next';
import { Link, useParams, useSearchParams } from 'react-router';
import { useSale } from '../../api/catalogue';
import { ApiError } from '../../api/client';
import { LazyStoreMap } from '../../components/map/LazyStoreMap';
import { Chip } from '../../components/ui/Chip';
import { FavouriteButton } from '../../components/FavouriteButton';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { ErrorState, LoadingState } from '../../components/ui/States';
import { discountLabel, endsLabel, formatAddress, formatDate, formatDistance } from '../../lib/format';
import { NotFoundPage } from '../placeholder/NotFoundPage';

export function SaleDetailPage() {
  const { id = '' } = useParams();
  const [params] = useSearchParams();
  const lat = params.get('lat');
  const lng = params.get('lng');
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const { data: sale, error, isPending, refetch } = useSale(id, lat && lng ? { lat, lng } : undefined);

  if (isPending) return <LoadingState />;
  if (error instanceof ApiError && error.status === 404) return <NotFoundPage />;
  if (error || !sale) return <ErrorState onRetry={() => void refetch()} />;

  const discount = discountLabel(sale, t);
  const center = lat && lng ? { lat: Number(lat), lng: Number(lng) } : undefined;

  return (
    <article className="flex flex-col gap-6">
      <Link to="/sales" className="text-sm font-medium text-ink-soft hover:text-ink">
        ← {t('sale.backToResults')}
      </Link>

      {sale.isSample && (
        <p role="note" className="rounded-2xl bg-amber-100 px-4 py-3 text-sm text-amber-900">
          {t('common.sampleNotice')}
        </p>
      )}

      <header className="rounded-3xl bg-ink px-6 py-8 text-white sm:px-10">
        <Link to={`/retailers/${sale.retailer.slug}`} className="text-sm font-semibold tracking-wide text-white/80 uppercase hover:underline">
          {sale.retailer.name}
        </Link>
        <h1 className="mt-2 max-w-3xl font-display text-3xl leading-tight font-semibold sm:text-4xl">{sale.title}</h1>
        <div className="mt-4 flex flex-wrap items-center gap-2">
          {discount && <span className="rounded-full bg-coral px-3 py-1 text-lg font-bold">{discount}</span>}
          <span className="rounded-full bg-white/15 px-3 py-1 text-sm">{t(`saleType.${sale.saleType}`)}</span>
          <span className="rounded-full bg-white/15 px-3 py-1 text-sm">{endsLabel(sale.endsAt, new Date(), t)}</span>
          {sale.isSample && <SampleBadge />}
        </div>
        <div className="mt-5">
          <FavouriteButton kind="retailers" id={sale.retailer.id} name={sale.retailer.name} tone="light" />
        </div>
      </header>

      <div className="grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="flex flex-col gap-6">
          {sale.description && <p className="text-lg leading-relaxed">{sale.description}</p>}

          <dl className="grid gap-4 rounded-2xl border border-line bg-white p-5 sm:grid-cols-2">
            <div>
              <dt className="text-xs font-semibold text-ink-soft uppercase">{t('sale.period')}</dt>
              <dd className="mt-1">
                {sale.endsAt
                  ? t('sale.validity', { from: formatDate(sale.startsAt, locale), to: formatDate(sale.endsAt, locale) })
                  : t('sale.validFrom', { from: formatDate(sale.startsAt, locale) })}
              </dd>
            </div>
            <div>
              <dt className="text-xs font-semibold text-ink-soft uppercase">{t('sale.channel')}</dt>
              <dd className="mt-1">{t(`channel.${sale.channel}`)}</dd>
            </div>
            <div>
              <dt className="text-xs font-semibold text-ink-soft uppercase">{t('sale.discount')}</dt>
              <dd className="mt-1">{discount ?? '–'}</dd>
            </div>
            <div>
              <dt className="text-xs font-semibold text-ink-soft uppercase">{t('sale.lastCheckedLabel')}</dt>
              <dd className="mt-1">{formatDate(sale.lastCheckedAt, locale, true)}</dd>
            </div>
            {sale.categories.length > 0 && (
              <div>
                <dt className="text-xs font-semibold text-ink-soft uppercase">{t('sale.categories')}</dt>
                <dd className="mt-1 flex flex-wrap gap-1.5">
                  {sale.categories.map((c) => <Chip key={c.id}>{c.name}</Chip>)}
                </dd>
              </div>
            )}
            {sale.brands.length > 0 && (
              <div>
                <dt className="text-xs font-semibold text-ink-soft uppercase">{t('sale.brands')}</dt>
                <dd className="mt-1 flex flex-wrap gap-1.5">
                  {sale.brands.map((b) => (
                    <span key={b.id} className="inline-flex items-center gap-1">
                      <Chip>{b.name}</Chip>
                      <FavouriteButton kind="brands" id={b.id} name={b.name} />
                    </span>
                  ))}
                </dd>
              </div>
            )}
          </dl>

          {sale.channel !== 'online' && (
            <section aria-labelledby="stores-heading" className="flex flex-col gap-3">
              <h2 id="stores-heading" className="font-display text-xl font-semibold">{t('sale.stores')}</h2>
              <p className="text-sm text-ink-soft">
                {sale.appliesToAllStores ? t('sale.allStores', { retailer: sale.retailer.name }) : t('sale.selectedStores')}
              </p>
              {sale.stores.length > 0 && (
                <>
                  <LazyStoreMap
                    center={center}
                    points={sale.stores.map((s) => ({
                      id: s.id, lat: s.lat, lng: s.lng, title: s.name, subtitle: formatAddress(s), href: `/stores/${s.id}`,
                    }))}
                  />
                  <ul className="divide-y divide-line rounded-2xl border border-line bg-white">
                    {sale.stores.map((s) => (
                      <li key={s.id} className="flex items-center justify-between gap-3 px-4 py-3">
                        <div>
                          <Link to={`/stores/${s.id}`} className="font-medium hover:underline">{s.name}</Link>
                          <p className="text-sm text-ink-soft">{formatAddress(s)}</p>
                        </div>
                        {s.distanceMeters != null && (
                          <span className="text-sm whitespace-nowrap text-ink-soft">{formatDistance(s.distanceMeters, locale)}</span>
                        )}
                      </li>
                    ))}
                  </ul>
                </>
              )}
            </section>
          )}
        </div>

        <aside className="flex flex-col gap-3 self-start rounded-2xl border border-line bg-white p-5 lg:sticky lg:top-24">
          <a
            href={sale.sourceUrl}
            target="_blank"
            rel="noopener noreferrer nofollow"
            className="rounded-full bg-coral px-5 py-3 text-center font-semibold text-white hover:bg-coral-dark"
          >
            {t('sale.source')} ↗
          </a>
          <p className="text-xs text-ink-soft">{t('sale.sourceHint')}</p>
          <p className="text-xs text-ink-soft">{t('sale.lastChecked', { date: formatDate(sale.lastCheckedAt, locale, true) })}</p>
        </aside>
      </div>
    </article>
  );
}
