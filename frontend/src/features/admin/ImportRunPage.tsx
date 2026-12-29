import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { ApiError } from '../../api/client';
import { useImportRun } from '../../api/imports';
import { ErrorState, LoadingState } from '../../components/ui/States';
import { formatDate } from '../../lib/format';
import { NotFoundPage } from '../placeholder/NotFoundPage';
import { OutcomeBadge, RunStatusBadge } from './importUi';
import { Panel } from './ui';

const counts = ['itemsSeen', 'itemsCreated', 'itemsUpdated', 'itemsUnchanged', 'itemsDuplicate', 'itemsSkipped', 'itemsFailed', 'salesExpired'] as const;

export function ImportRunPage() {
  const { id } = useParams();
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const detail = useImportRun(id);

  if (detail.isPending) return <LoadingState />;
  if (detail.error instanceof ApiError && detail.error.status === 404) return <NotFoundPage />;
  if (detail.isError) return <ErrorState onRetry={() => void detail.refetch()} />;

  const { run, items, errors } = detail.data;
  return (
    <div className="flex flex-col gap-6">
      <Link to={`/admin/data-sources/${run.dataSourceId}`} className="text-sm text-ink-soft hover:underline">← {run.dataSourceName}</Link>
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="font-display text-3xl font-semibold">{t('admin.imports.runTitle')}</h1>
        <RunStatusBadge status={run.status} />
      </div>
      <p className="text-sm text-ink-soft">
        {t(`admin.imports.trigger.${run.trigger}`)} · {formatDate(run.startedAt, locale, true)}
        {run.finishedAt && <> – {formatDate(run.finishedAt, locale, true)}</>}
      </p>
      {run.message && <p role="alert" className="rounded-xl border border-coral/40 bg-coral/5 px-4 py-3 text-sm text-coral-dark">{run.message}</p>}

      <ul className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        {counts.map((key) => (
          <li key={key} className="rounded-2xl border border-line bg-white p-4">
            <span className="block text-2xl font-semibold">{run[key]}</span>
            <span className="text-sm text-ink-soft">{t(`admin.imports.field.${key}`)}</span>
          </li>
        ))}
      </ul>

      {errors.length > 0 && (
        <Panel title={t('admin.imports.errors')}>
          <ul className="divide-y divide-line text-sm">
            {errors.map((e) => (
              <li key={e.id} className="py-2">
                <span className="mr-2 rounded bg-coral/10 px-1.5 py-0.5 font-mono text-xs text-coral-dark">{e.code}</span>
                {e.externalRef && <span className="mr-2 font-mono text-xs text-ink-soft">{e.externalRef}</span>}
                {e.message}
              </li>
            ))}
          </ul>
        </Panel>
      )}

      <Panel title={t('admin.imports.items')}>
        {items.length === 0 ? (
          <p className="text-sm text-ink-soft">{t('admin.imports.noItems')}</p>
        ) : (
          <ul className="divide-y divide-line text-sm">
            {items.map((item) => (
              <li key={item.id} className="py-3">
                <div className="flex flex-wrap items-center gap-2">
                  <OutcomeBadge outcome={item.outcome} />
                  <span className="font-mono text-xs text-ink-soft">{item.externalRef}</span>
                  {item.saleId && (
                    <Link to={`/admin/sales/${item.saleId}`} className="font-medium hover:underline">{item.saleTitle ?? item.saleId}</Link>
                  )}
                </div>
                <details className="mt-2">
                  <summary className="cursor-pointer text-xs text-ink-soft">{t('admin.imports.payload')}</summary>
                  <pre className="mt-2 max-h-80 overflow-auto rounded-lg bg-ink/5 p-3 text-xs">{JSON.stringify(item.payload, null, 2)}</pre>
                </details>
              </li>
            ))}
          </ul>
        )}
      </Panel>
    </div>
  );
}
