import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { useAdminSales, useSaleStats } from '../../api/admin';
import { useDuplicateCount, useImportRuns } from '../../api/imports';
import { RunCounts, RunStatusBadge, RunTime } from './importUi';
import { LoadingState } from '../../components/ui/States';
import { formatDate } from '../../lib/format';
import { Panel } from './ui';

export function AdminDashboard() {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const stats = useSaleStats();
  const pending = useAdminSales({ status: 'pendingReview' });
  const duplicates = useDuplicateCount();
  const runs = useImportRuns({ pageSize: 5 });

  return (
    <div className="flex flex-col gap-6">
      <h1 className="font-display text-3xl font-semibold">{t('admin.dashboard.title')}</h1>

      {stats.isPending ? (
        <LoadingState />
      ) : (
        <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-6">
          {stats.data?.map((s) => (
            <li key={s.status}>
              <Link to={`/admin/sales?status=${s.status}`} className="block rounded-2xl border border-line bg-white p-4 hover:border-coral">
                <span className="block text-2xl font-semibold">{s.count}</span>
                <span className="text-sm text-ink-soft">{t(`admin.status.${s.status}`)}</span>
              </Link>
            </li>
          ))}
        </ul>
      )}

      <Panel
        title={t('admin.dashboard.reviewQueue')}
        actions={<Link to="/admin/sales/new" className="text-sm font-semibold text-coral-dark hover:underline">+ {t('admin.sales.new')}</Link>}
      >
        {pending.data && pending.data.items.length === 0 ? (
          <p className="text-sm text-ink-soft">{t('admin.dashboard.queueEmpty')}</p>
        ) : (
          <ul className="divide-y divide-line">
            {pending.data?.items.map((sale) => (
              <li key={sale.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
                <div>
                  <Link to={`/admin/sales/${sale.id}`} className="font-medium hover:underline">{sale.title}</Link>
                  <p className="text-xs text-ink-soft">{sale.retailerName} · {formatDate(sale.updatedAt, locale, true)}</p>
                </div>
                <Link to={`/admin/sales/${sale.id}`} className="text-sm font-semibold text-coral-dark hover:underline">
                  {t('admin.dashboard.review')}
                </Link>
              </li>
            ))}
          </ul>
        )}
      </Panel>

      <div className="grid gap-6 lg:grid-cols-2">
        <Panel
          title={t('admin.dashboard.duplicates')}
          actions={<Link to="/admin/duplicates" className="text-sm font-semibold text-coral-dark hover:underline">{t('admin.dashboard.review')}</Link>}
        >
          <p className="text-sm">
            {duplicates.data ? t('admin.dashboard.duplicatesOpen', { count: duplicates.data.open }) : '…'}
          </p>
        </Panel>
        <Panel
          title={t('admin.dashboard.imports')}
          actions={<Link to="/admin/data-sources" className="text-sm font-semibold text-coral-dark hover:underline">{t('admin.nav.dataSources')}</Link>}
        >
          {runs.data && runs.data.items.length === 0 ? (
            <p className="text-sm text-ink-soft">{t('admin.imports.noRuns')}</p>
          ) : (
            <ul className="divide-y divide-line">
              {runs.data?.items.map((r) => (
                <li key={r.id} className="flex items-center justify-between gap-2 py-2">
                  <div className="flex min-w-0 flex-col">
                    <Link to={`/admin/import-runs/${r.id}`} className="truncate text-sm font-medium hover:underline">{r.dataSourceName}</Link>
                    <RunTime run={r} locale={locale} />
                    <RunCounts run={r} />
                  </div>
                  <RunStatusBadge status={r.status} />
                </li>
              ))}
            </ul>
          )}
        </Panel>
      </div>
    </div>
  );
}
