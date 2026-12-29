import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useAuditLog } from '../../api/admin';
import { EmptyState, LoadingState } from '../../components/ui/States';
import { formatDate } from '../../lib/format';
import { inputClass } from './ui';

const entityTypes = ['sales', 'retailers', 'stores', 'brands', 'sale_stores', 'sale_brands', 'sale_categories', 'sale_translations', 'retailer_brands', 'user_roles'];

export function AuditLogPage() {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const [params, setParams] = useSearchParams();
  const entityType = params.get('entityType') ?? '';
  const page = Number(params.get('page') ?? 1);
  const log = useAuditLog({ entityType: entityType || undefined, page });
  const pages = log.data ? Math.max(1, Math.ceil(log.data.total / log.data.pageSize)) : 1;

  return (
    <div className="flex flex-col gap-5">
      <h1 className="font-display text-3xl font-semibold">{t('admin.nav.audit')}</h1>
      <label htmlFor="audit-type" className="sr-only">{t('admin.audit.entityType')}</label>
      <select id="audit-type" value={entityType} className={`${inputClass} sm:w-64`}
        onChange={(e) => setParams(e.target.value ? { entityType: e.target.value } : {})}>
        <option value="">{t('admin.audit.allTypes')}</option>
        {entityTypes.map((type) => <option key={type} value={type}>{type}</option>)}
      </select>

      {log.isPending ? (
        <LoadingState />
      ) : !log.data?.items.length ? (
        <EmptyState title={t('admin.audit.none')} />
      ) : (
        <ul className="divide-y divide-line rounded-2xl border border-line bg-white text-sm">
          {log.data.items.map((entry) => (
            <li key={entry.id} className="px-4 py-3">
              <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
                <span className="font-semibold">{t(`admin.audit.action.${entry.action}`)}</span>
                <span className="rounded bg-ink/5 px-1.5 py-0.5 font-mono text-xs">{entry.entityType}</span>
                {entry.entityType === 'sales' ? (
                  <Link to={`/admin/sales/${entry.entityId}`} className="font-mono text-xs text-coral-dark hover:underline">{entry.entityId}</Link>
                ) : (
                  <span className="font-mono text-xs text-ink-soft">{entry.entityId}</span>
                )}
                <span className="ml-auto text-xs text-ink-soft">{entry.actorEmail ?? t('admin.audit.system')} · {formatDate(entry.at, locale, true)}</span>
              </div>
              {entry.changes && (
                <details className="mt-2">
                  <summary className="cursor-pointer text-xs text-ink-soft">{t('admin.audit.changes')}</summary>
                  <pre className="mt-2 max-h-64 overflow-auto rounded-lg bg-ink/5 p-3 text-xs">{JSON.stringify(JSON.parse(entry.changes), null, 2)}</pre>
                </details>
              )}
            </li>
          ))}
        </ul>
      )}

      {pages > 1 && (
        <nav aria-label={t('search.pagination')} className="flex items-center justify-center gap-3 text-sm">
          <button type="button" disabled={page <= 1} onClick={() => setParams({ ...(entityType ? { entityType } : {}), page: String(page - 1) })} className="rounded-full border border-line bg-white px-4 py-2 disabled:opacity-40">{t('search.prev')}</button>
          <span>{t('search.page', { page, pages })}</span>
          <button type="button" disabled={page >= pages} onClick={() => setParams({ ...(entityType ? { entityType } : {}), page: String(page + 1) })} className="rounded-full border border-line bg-white px-4 py-2 disabled:opacity-40">{t('search.next')}</button>
        </nav>
      )}
    </div>
  );
}
