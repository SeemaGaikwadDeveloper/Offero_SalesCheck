import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import type { SaleListItem, SearchCenter } from '../../api/types';
import { Chip } from '../../components/ui/Chip';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { discountLabel, endsLabel, formatDistance } from '../../lib/format';

export function SaleCard({ sale, center }: { sale: SaleListItem; center?: SearchCenter }) {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const discount = discountLabel(sale, t);
  const href =
    center && center.source !== 'city'
      ? `/sales/${sale.id}?${new URLSearchParams({ lat: String(center.lat), lng: String(center.lng) }).toString()}`
      : `/sales/${sale.id}`;

  return (
    <article className="group relative flex flex-col rounded-2xl border border-line bg-white p-4 transition hover:-translate-y-0.5 hover:border-coral focus-within:border-coral">
      <div className="flex items-start justify-between gap-3">
        <p className="text-xs font-semibold tracking-wide text-ink-soft uppercase">{sale.retailer.name}</p>
        {discount && (
          <span className="shrink-0 rounded-full bg-coral px-2.5 py-1 text-sm font-bold whitespace-nowrap text-white">
            {discount}
          </span>
        )}
      </div>
      <h3 className="mt-2 font-display text-lg leading-snug font-semibold">
        <Link to={href} className="after:absolute after:inset-0 focus:outline-none">
          {sale.title}
        </Link>
      </h3>
      <div className="mt-3 flex flex-wrap gap-1.5">
        <Chip>{t(`saleType.${sale.saleType}`)}</Chip>
        <Chip>{t(`channel.${sale.channel}`)}</Chip>
        {sale.isSample && <SampleBadge />}
      </div>
      <div className="mt-auto flex items-center justify-between gap-2 pt-4 text-sm text-ink-soft">
        <span>{endsLabel(sale.endsAt, new Date(), t)}</span>
        {sale.distanceMeters != null ? (
          <span>{t('sale.distance', { distance: formatDistance(sale.distanceMeters, locale) })}</span>
        ) : sale.channel === 'online' ? (
          <span>{t('sale.onlineOnly')}</span>
        ) : null}
      </div>
    </article>
  );
}
