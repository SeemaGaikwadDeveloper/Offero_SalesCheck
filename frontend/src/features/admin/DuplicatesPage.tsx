import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useAdminMutation } from '../../api/admin';
import { isAdmin, useMe } from '../../api/auth';
import { type DuplicateCandidate, type DuplicateSaleRef, type DuplicateStatus, importsApi, useDuplicates } from '../../api/imports';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/States';
import { formatDate } from '../../lib/format';
import { buttonSecondary, inputClass, problemMessage, StatusBadge } from './ui';

const statuses: DuplicateStatus[] = ['open', 'merged', 'dismissed'];

export function DuplicatesPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const status = (statuses.find((s) => s === params.get('status')) ?? 'open');
  const list = useDuplicates({ status });
  const { data: me } = useMe();
  const admin = isAdmin(me);
  const dismiss = useAdminMutation(importsApi.dismissDuplicate);
  const merge = useAdminMutation(importsApi.mergeDuplicate);
  const error = problemMessage(dismiss.error ?? merge.error, t('common.error'));

  return (
    <div className="flex flex-col gap-5">
      <h1 className="font-display text-3xl font-semibold">{t('admin.nav.duplicates')}</h1>
      <p className="max-w-3xl text-sm text-ink-soft">{t('admin.duplicates.intro')}</p>
      <label htmlFor="dup-status" className="sr-only">{t('admin.duplicates.status')}</label>
      <select id="dup-status" value={status} className={`${inputClass} sm:w-56`}
        onChange={(e) => setParams(e.target.value === 'open' ? {} : { status: e.target.value })}>
        {statuses.map((s) => <option key={s} value={s}>{t(`admin.duplicates.statuses.${s}`)}</option>)}
      </select>
      {error && <p role="alert" className="text-sm font-medium text-coral-dark">{error}</p>}

      {list.isPending ? (
        <LoadingState />
      ) : list.isError ? (
        <ErrorState onRetry={() => void list.refetch()} />
      ) : list.data.items.length === 0 ? (
        <EmptyState title={t('admin.duplicates.none')} />
      ) : (
        <ul className="flex flex-col gap-4">
          {list.data.items.map((pair) => (
            <DuplicatePair
              key={pair.id}
              pair={pair}
              canMerge={admin}
              busy={dismiss.isPending || merge.isPending}
              onDismiss={() => dismiss.mutate(pair.id)}
              onKeep={(keepSaleId) => merge.mutate({ id: pair.id, keepSaleId })}
            />
          ))}
        </ul>
      )}
    </div>
  );
}

interface PairProps {
  pair: DuplicateCandidate;
  canMerge: boolean;
  busy: boolean;
  onDismiss: () => void;
  onKeep: (saleId: string) => void;
}

function DuplicatePair({ pair, canMerge, busy, onDismiss, onKeep }: PairProps) {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const open = pair.status === 'open';
  return (
    <li className="rounded-2xl border border-line bg-white p-4">
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm">
          <span className="font-semibold">{t('admin.duplicates.similarity', { pct: Math.round(pair.score * 100) })}</span>
          <span className="text-ink-soft"> · {formatDate(pair.createdAt, locale, true)}</span>
        </p>
        {open && (
          <button type="button" className={buttonSecondary} disabled={busy} onClick={onDismiss}>{t('admin.duplicates.dismiss')}</button>
        )}
      </div>
      <div className="grid gap-3 md:grid-cols-2">
        <SaleSide label={t('admin.duplicates.newSale')} sale={pair.sale} canKeep={open && canMerge} busy={busy} onKeep={onKeep} />
        <SaleSide label={t('admin.duplicates.existingSale')} sale={pair.existing} canKeep={open && canMerge} busy={busy} onKeep={onKeep} />
      </div>
    </li>
  );
}

function SaleSide({ label, sale, canKeep, busy, onKeep }: {
  label: string; sale: DuplicateSaleRef; canKeep: boolean; busy: boolean; onKeep: (id: string) => void;
}) {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const discount = sale.discountMaxPct === null
    ? null
    : sale.discountMinPct !== null && sale.discountMinPct !== sale.discountMaxPct
      ? `${sale.discountMinPct}–${sale.discountMaxPct} %`
      : `${sale.discountMaxPct} %`;
  return (
    <section aria-label={label} className="flex flex-col gap-1 rounded-xl bg-paper p-3 text-sm">
      <p className="text-xs font-semibold tracking-wide text-ink-soft uppercase">{label}</p>
      <div className="flex flex-wrap items-center gap-2">
        <Link to={`/admin/sales/${sale.id}`} className="font-medium hover:underline">{sale.title}</Link>
        <StatusBadge status={sale.status} />
        {sale.isSample && <SampleBadge />}
      </div>
      <p className="text-xs text-ink-soft">
        {sale.retailerName}{discount && <> · {discount}</>} · {formatDate(sale.startsAt, locale)}
        {sale.endsAt && <> – {formatDate(sale.endsAt, locale)}</>}
      </p>
      <p className="text-xs text-ink-soft">{sale.dataSourceName ?? t('admin.duplicates.manual')}</p>
      <a href={sale.sourceUrl} target="_blank" rel="noreferrer noopener" className="truncate text-xs text-coral-dark hover:underline">{sale.sourceUrl}</a>
      {canKeep && (
        <button type="button" className={`${buttonSecondary} mt-2 self-start`} disabled={busy} onClick={() => onKeep(sale.id)}>
          {t('admin.duplicates.keepThis')}
        </button>
      )}
    </section>
  );
}
