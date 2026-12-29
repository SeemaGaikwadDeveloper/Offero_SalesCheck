import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { saleStatuses, useAdminSales } from '../../api/admin';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/States';
import { formatDate } from '../../lib/format';
import { buttonPrimary, inputClass, StatusBadge } from './ui';

export function AdminSalesPage() {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const [params, setParams] = useSearchParams();
  const status = params.get('status') ?? '';
  const q = params.get('q') ?? '';
  const page = Number(params.get('page') ?? 1);
  const [query, setQuery] = useState(q);
  const sales = useAdminSales({ status: status || undefined, q: q || undefined, page });

  const update = (key: string, value: string) => {
    const next = new URLSearchParams(params);
    if (value) next.set(key, value);
    else next.delete(key);
    if (key !== 'page') next.delete('page');
    setParams(next);
  };

  const onSearch = (event: FormEvent) => {
    event.preventDefault();
    update('q', query.trim());
  };

  const pages = sales.data ? Math.max(1, Math.ceil(sales.data.total / sales.data.pageSize)) : 1;

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="font-display text-3xl font-semibold">{t('admin.nav.sales')}</h1>
        <Link to="/admin/sales/new" className={buttonPrimary}>+ {t('admin.sales.new')}</Link>
      </div>

      <div className="flex flex-col gap-3 sm:flex-row">
        <form onSubmit={onSearch} className="flex-1" role="search">
          <label htmlFor="admin-sales-q" className="sr-only">{t('admin.sales.search')}</label>
          <input id="admin-sales-q" type="search" value={query} onChange={(e) => setQuery(e.target.value)}
            placeholder={t('admin.sales.search')} className={inputClass} />
        </form>
        <label htmlFor="admin-sales-status" className="sr-only">{t('admin.sales.status')}</label>
        <select id="admin-sales-status" value={status} onChange={(e) => update('status', e.target.value)} className={`${inputClass} sm:w-56`}>
          <option value="">{t('admin.sales.allStatuses')}</option>
          {saleStatuses.map((s) => <option key={s} value={s}>{t(`admin.status.${s}`)}</option>)}
        </select>
      </div>

      {sales.isPending ? (
        <LoadingState />
      ) : sales.isError ? (
        <ErrorState onRetry={() => void sales.refetch()} />
      ) : sales.data.items.length === 0 ? (
        <EmptyState title={t('admin.sales.none')} />
      ) : (
        <div className="overflow-x-auto rounded-2xl border border-line bg-white">
          <table className="w-full text-left text-sm">
            <thead className="border-b border-line text-xs text-ink-soft uppercase">
              <tr>
                <th className="px-4 py-3">{t('admin.sales.title')}</th>
                <th className="px-4 py-3">{t('admin.sales.retailer')}</th>
                <th className="px-4 py-3">{t('admin.sales.status')}</th>
                <th className="px-4 py-3">{t('admin.sales.period')}</th>
                <th className="px-4 py-3">{t('admin.sales.updated')}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-line">
              {sales.data.items.map((sale) => (
                <tr key={sale.id}>
                  <td className="px-4 py-3">
                    <Link to={`/admin/sales/${sale.id}`} className="font-medium hover:underline">{sale.title}</Link>
                    <div className="mt-1 flex gap-1.5 text-xs text-ink-soft">
                      {t(`saleType.${sale.saleType}`)}
                      {sale.discountMaxPct != null && <> · {t('discount.upTo', { max: sale.discountMaxPct })}</>}
                      {sale.isSample && <SampleBadge />}
                    </div>
                  </td>
                  <td className="px-4 py-3">{sale.retailerName}</td>
                  <td className="px-4 py-3"><StatusBadge status={sale.status} /></td>
                  <td className="px-4 py-3 whitespace-nowrap">
                    {formatDate(sale.startsAt, locale)} – {sale.endsAt ? formatDate(sale.endsAt, locale) : '…'}
                  </td>
                  <td className="px-4 py-3 whitespace-nowrap text-ink-soft">{formatDate(sale.updatedAt, locale, true)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {pages > 1 && (
        <nav aria-label={t('search.pagination')} className="flex items-center justify-center gap-3 text-sm">
          <button type="button" disabled={page <= 1} onClick={() => update('page', String(page - 1))} className="rounded-full border border-line bg-white px-4 py-2 disabled:opacity-40">{t('search.prev')}</button>
          <span>{t('search.page', { page, pages })}</span>
          <button type="button" disabled={page >= pages} onClick={() => update('page', String(page + 1))} className="rounded-full border border-line bg-white px-4 py-2 disabled:opacity-40">{t('search.next')}</button>
        </nav>
      )}
    </div>
  );
}
