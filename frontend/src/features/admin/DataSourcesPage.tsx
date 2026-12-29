import { useTranslation } from 'react-i18next';
import { Link, useNavigate } from 'react-router';
import { useAdminMutation } from '../../api/admin';
import { isAdmin, useMe } from '../../api/auth';
import { importsApi, useDataSources, useImportRuns } from '../../api/imports';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/States';
import { formatDate } from '../../lib/format';
import { RunCounts, RunStatusBadge, RunTime } from './importUi';
import { buttonPrimary, buttonSecondary, Panel, problemMessage } from './ui';

export function DataSourcesPage() {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const { data: me } = useMe();
  const admin = isAdmin(me);
  const navigate = useNavigate();
  const sources = useDataSources();
  const runs = useImportRuns({ pageSize: 10 });
  const run = useAdminMutation(importsApi.runDataSource);

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="font-display text-3xl font-semibold">{t('admin.nav.dataSources')}</h1>
        <div className="flex flex-wrap gap-2">
          {admin && (
            <a href="/hangfire" target="_blank" rel="noreferrer" className={buttonSecondary}>{t('admin.imports.jobDashboard')}</a>
          )}
          {admin && <Link to="/admin/data-sources/new" className={buttonPrimary}>+ {t('admin.imports.newSource')}</Link>}
        </div>
      </div>
      <p className="max-w-3xl text-sm text-ink-soft">{t('admin.imports.intro')}</p>

      {run.error && <p role="alert" className="text-sm font-medium text-coral-dark">{problemMessage(run.error, t('admin.imports.runFailed'))}</p>}
      {run.isSuccess && (
        <p role="status" className="text-sm font-medium text-emerald-800">
          {run.data.runId ? t('admin.imports.runDone') : t('admin.imports.runQueued')}
        </p>
      )}

      {sources.isPending ? (
        <LoadingState />
      ) : sources.isError ? (
        <ErrorState onRetry={() => void sources.refetch()} />
      ) : sources.data.length === 0 ? (
        <EmptyState title={t('admin.imports.noSources')} />
      ) : (
        <ul className="divide-y divide-line rounded-2xl border border-line bg-white">
          {sources.data.map((s) => (
            <li key={s.id} className="flex flex-wrap items-center gap-x-4 gap-y-2 px-4 py-3">
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                  <Link to={`/admin/data-sources/${s.id}`} className="font-medium hover:underline">{s.name}</Link>
                  {s.isSample && <SampleBadge />}
                  {!s.isEnabled && <span className="rounded-full bg-ink/5 px-2 py-0.5 text-xs text-ink-soft">{t('admin.imports.disabled')}</span>}
                  {s.autoPublish && <span className="rounded-full bg-sky-100 px-2 py-0.5 text-xs text-sky-900">{t('admin.imports.autoPublish')}</span>}
                </div>
                <p className="text-xs text-ink-soft">
                  {s.retailerName} · {s.connectorType} · {s.scheduleCron ? t('admin.imports.scheduled', { cron: s.scheduleCron }) : t('admin.imports.manualOnly')}
                </p>
                <p className="text-xs text-ink-soft">
                  {s.lastRunAt ? t('admin.imports.lastRun', { date: formatDate(s.lastRunAt, locale, true) }) : t('admin.imports.neverRun')}
                </p>
              </div>
              {s.lastRunStatus && <RunStatusBadge status={s.lastRunStatus} />}
              {admin && (
                <button type="button" className={buttonSecondary} disabled={run.isPending}
                  onClick={() => run.mutate(s.id, { onSuccess: (r) => { if (r.runId) void navigate(`/admin/import-runs/${r.runId}`); } })}>
                  {t('admin.imports.runNow')}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}

      <Panel title={t('admin.imports.recentRuns')}>
        {runs.data && runs.data.items.length === 0 ? (
          <p className="text-sm text-ink-soft">{t('admin.imports.noRuns')}</p>
        ) : (
          <ul className="divide-y divide-line">
            {runs.data?.items.map((r) => (
              <li key={r.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
                <div className="flex min-w-0 flex-col">
                  <Link to={`/admin/import-runs/${r.id}`} className="font-medium hover:underline">{r.dataSourceName}</Link>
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
  );
}
